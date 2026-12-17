using System;
using System.Collections.Generic;
using System.Linq;
using Crestron.SimplSharp;
using Crestron.SimplSharpPro.DeviceSupport;
using PepperDash.Core;
using PepperDash.Core.Logging;
using PepperDash.Essentials.Core;
using PepperDash.Essentials.Core.Bridges;
using PepperDash.Essentials.Core.Config;
using PepperDash.Essentials.Core.DeviceInfo;
using PepperDash.Essentials.Devices.Common.DSP;

namespace PDT.Plugins.Shure.DSP
{
    public class ShureDspDevice : DspBase, IDspPresets, ICommunicationMonitor, IDeviceInfoProvider, IOnline, IHasFeedback, IBridgeAdvanced
    {
        private readonly ShureDspPropertiesConfig _props;
        private readonly IBasicCommunication _comms;
        private readonly CTimer _poll;
        private readonly IDictionary<ShureP300ChannelEnum, ShureDspFader> _controlPoints;

        private bool _ipChanged;
        public BoolFeedback IpChangeFeedback;
        private DeviceConfig _dc;

        private DeviceInfo _currentDeviceInfo = new DeviceInfo
        {
            FirmwareVersion = "",
            HostName = "",
            IpAddress = "",
            SerialNumber = ""
        };

        public static int MapVolume(short level)
        {
            const float inputMin = 0;
            const float inputMax = 1400;

            const float outputMin = 0;
            const float outputMax = ushort.MaxValue;

            var normalized = (level - inputMin) / (inputMax - inputMin);
            var mappedValue = (int)(normalized * (outputMax - outputMin) + outputMin);

            return mappedValue;
        }

        public ShureDspDevice(string key, string name, ShureDspPropertiesConfig props, IBasicCommunication comms, DeviceConfig dc) : base(key, name)
        {
            _props = props;
            _comms = comms;
            _dc = dc;

            _controlPoints = new Dictionary<ShureP300ChannelEnum, ShureDspFader>
            {
                {ShureP300ChannelEnum.DanteMicInput01, new ShureDspFader(this, ShureP300ChannelEnum.DanteMicInput01)},
                {ShureP300ChannelEnum.DanteMicInput02, new ShureDspFader(this, ShureP300ChannelEnum.DanteMicInput02)},
                {ShureP300ChannelEnum.DanteMicInput03, new ShureDspFader(this, ShureP300ChannelEnum.DanteMicInput03)},
                {ShureP300ChannelEnum.DanteMicInput04, new ShureDspFader(this, ShureP300ChannelEnum.DanteMicInput04)},
                {ShureP300ChannelEnum.DanteMicInput05, new ShureDspFader(this, ShureP300ChannelEnum.DanteMicInput05)},
                {ShureP300ChannelEnum.DanteMicInput06, new ShureDspFader(this, ShureP300ChannelEnum.DanteMicInput06)},
                {ShureP300ChannelEnum.DanteMicInput07, new ShureDspFader(this, ShureP300ChannelEnum.DanteMicInput07)},
                {ShureP300ChannelEnum.DanteMicInput08, new ShureDspFader(this, ShureP300ChannelEnum.DanteMicInput08)},
                {ShureP300ChannelEnum.DanteInput09, new ShureDspFader(this, ShureP300ChannelEnum.DanteInput09)},
                {ShureP300ChannelEnum.DanteInput10, new ShureDspFader(this, ShureP300ChannelEnum.DanteInput10)},
                {ShureP300ChannelEnum.AnalogInput11, new ShureDspFader(this, ShureP300ChannelEnum.AnalogInput11)},
                {ShureP300ChannelEnum.AnalogInput12, new ShureDspFader(this, ShureP300ChannelEnum.AnalogInput12)},
                {ShureP300ChannelEnum.UsbInput, new ShureDspFader(this, ShureP300ChannelEnum.UsbInput)},
                {ShureP300ChannelEnum.MobileInput, new ShureDspFader(this, ShureP300ChannelEnum.MobileInput)},
                {ShureP300ChannelEnum.DanteOutput1, new ShureDspFader(this, ShureP300ChannelEnum.DanteOutput1)},
                {ShureP300ChannelEnum.DanteOutput2, new ShureDspFader(this, ShureP300ChannelEnum.DanteOutput2)},
                {ShureP300ChannelEnum.AnalogOutput1, new ShureDspFader(this, ShureP300ChannelEnum.AnalogOutput1)},
                {ShureP300ChannelEnum.AnalogOutput2, new ShureDspFader(this, ShureP300ChannelEnum.AnalogOutput2)},
                {ShureP300ChannelEnum.UsbOutput, new ShureDspFader(this, ShureP300ChannelEnum.UsbOutput)},
                {ShureP300ChannelEnum.MobileOutput, new ShureDspFader(this, ShureP300ChannelEnum.MobileOutput)},
                {ShureP300ChannelEnum.AutomixerOutput, new ShureDspFader(this, ShureP300ChannelEnum.AutomixerOutput)},
                {ShureP300ChannelEnum.AecReference, new ShureDspFader(this, ShureP300ChannelEnum.AecReference)},
            };

            Presets = new Dictionary<string, IKeyName>(StringComparer.OrdinalIgnoreCase);
            for (var i = 1; i <= 10; i++)
            {
                var presetName = string.Format("PRESET {0:D2}", i);
                Presets.Add(presetName, new ShureDspPreset { Key = presetName, Name = presetName });
            }

            _poll = new CTimer(_ =>
            {
                SendText("< GET 00 AUDIO_GAIN_HI_RES >");
                SendText("< GET 00 AUDIO_MUTE >");
            }, Timeout.Infinite);

            var gather = new CommunicationGather(comms, ">");
            gather.LineReceived += GatherOnLineReceived;

            CommunicationMonitor = new GenericCommunicationMonitor(this, comms, 30000, 60000, 120000, "< GET MODEL >");
            CommunicationMonitor.IsOnlineFeedback.OutputChange += (sender, args) =>
            {
                if (args.BoolValue)
                {
                    SendText("< GET 00 ALL>");
                    _poll.Reset(10000, 10000);
                }
                else
                {
                    _poll.Stop();
                }
            };

            IpChangeFeedback = new BoolFeedback(Key + "-IpChange", () => _ipChanged);

            Feedbacks = new FeedbackCollection<PepperDash.Essentials.Core.Feedback>
            {
                IsOnline, IpChangeFeedback
            };

            foreach (var shureDspFader in _controlPoints.Values)
            {
                DeviceManager.AddDevice(shureDspFader);
                Feedbacks.Add(shureDspFader.MuteFeedback);
                Feedbacks.Add(shureDspFader.VolumeLevelFeedback);

                var fader = shureDspFader;

                fader.VolumeLevelFeedback.OutputChange += (sender, args) =>
                    this.LogDebug("Volume update:{0}|{1}", fader.Key, args.IntValue);

                fader.MuteFeedback.OutputChange += (sender, args) =>
                    this.LogDebug("Mute update:{0}|{1}", fader.Key, args.BoolValue);
            }

            CrestronConsole.AddNewConsoleCommand(RecallPreset, Key + "PRESET", "Recalls a preset by string", ConsoleAccessLevelEnum.AccessAdministrator);
            CrestronConsole.AddNewConsoleCommand(TestVolume, Key + "VOLUME", "Recalls a preset by string", ConsoleAccessLevelEnum.AccessAdministrator);
        }

        public override void Initialize()
        {
            _comms.Connect();
            CommunicationMonitor.Start();
        }

        private void UpdateFeedbacks()
        {
            IsOnline.FireUpdate();
        }

        #region LinkToApi

        /// <summary>
        /// Links the plugin device to the EISC bridge
        /// </summary>
        /// <param name="trilist"></param>
        /// <param name="joinStart"></param>
        /// <param name="joinMapKey"></param>
        /// <param name="bridge"></param>
        public void LinkToApi(BasicTriList trilist, uint joinStart, string joinMapKey, EiscApiAdvanced bridge)
        {
            var joinMap = new ShureDspBridgeJoinMap(joinStart);

            // This adds the join map to the collection on the bridge
            if (bridge != null)
            {
                bridge.AddJoinMap(Key, joinMap);
            }

            var customJoins = JoinMapHelper.TryGetJoinMapAdvancedForDevice(joinMapKey);

            if (customJoins != null)
            {
                joinMap.SetCustomJoinData(customJoins);
            }

            this.LogDebug("Linking to Trilist '{0}'", trilist.ID.ToString("X"));
            this.LogDebug("Linking to Bridge Type {0}", GetType().Name);

            // links to bridge
            trilist.SetString(joinMap.DeviceName.JoinNumber, Name);
            if(IsOnline != null) IsOnline.LinkInputSig(trilist.BooleanInput[joinMap.IsOnline.JoinNumber]);          

            trilist.OnlineStatusChange += (o, a) =>
            {
                if (!a.DeviceOnLine) return;
                trilist.SetString(joinMap.DeviceName.JoinNumber, Name);
                UpdateFeedbacks();
            };

            JoinDataComplete setIpJoinData;
            if (joinMap.Joins.TryGetValue("SetIpAddress", out setIpJoinData))
            {
                trilist.SetStringSigAction(setIpJoinData.JoinNumber, SetIpAddress);
                this.LogDebug("Registered SetIpAddress to join {0}", setIpJoinData.JoinNumber);

            }

            JoinDataComplete ipSetFbJoinData;
            if (joinMap.Joins.TryGetValue("IpAddressSetFeedback", out ipSetFbJoinData))
            {
                IpChangeFeedback.OutputChange += (o, a) =>
                {
                    if (!a.BoolValue) return;
                    trilist.PulseBool(ipSetFbJoinData.JoinNumber, 1000);
                    _ipChanged = false;
                    IpChangeFeedback.FireUpdate();
                };
            }
        }
        #endregion

        protected void CustomSetConfig(DeviceConfig config)
        {
            ConfigWriter.UpdateDeviceConfig(_dc);

            this.LogInformation("IP address changed to {0}. Restart Essentials to take effect.", _dc.Properties["control"]["tcpSshProperties"]["address"].ToString());

            _ipChanged = true;
            IpChangeFeedback.FireUpdate();
        }

        private void SetIpAddress(string hostname)
        {
            try
            {
                this.LogInformation("SetIpAddress called with hostname: '{0}'", hostname);

                var currentHostname = _dc.Properties["control"]["tcpSshProperties"]["address"].ToString();

                this.LogInformation("Current hostname is: '{0}'", currentHostname);

                if (hostname.Length <= 2)
                {
                    this.LogWarning("Hostname is too short; ignoring.");

                    return;
                }
                if (currentHostname == hostname)
                {
                    this.LogInformation("Hostname is the same as current; no change needed.");

                    return;
                }
                //UpdateHostname(hostname);

                _dc.Properties["control"]["tcpSshProperties"]["address"] = hostname;
                this.LogInformation("New hostname set to: '{0}'", hostname);

                CustomSetConfig(_dc);
            }
            catch (Exception e)
            {

                this.LogError(e, "Error SetIpAddress");
            }
        }

        private void GatherOnLineReceived(object sender, GenericCommMethodReceiveTextArgs genericCommMethodReceiveTextArgs)
        {
            var rx = genericCommMethodReceiveTextArgs.Text.Trim();
            ParseResponse(rx);
        }

        public void ParseResponse(string response)
        {
            // < REP xx AUDIO_MUTE ON >
            // < REP xx AUDIO_GAIN_HI_RES yyyy > 
            // Where yyyy takes on the ASCII values
            // of 0000 to 1400. yyyy is in steps of onetenth
            // of a dB.

            const string muteIdentifier = "AUDIO_MUTE";
            const string levelIdentifier = "AUDIO_GAIN";
            const string firmwareIdentifier = "FW_VER";
            const string serialNumberIdentifier = "SERIAL_NUM";
            const string ipIdentifier = "IP_ADDR_NET_AUDIO_PRIMARY";

            try
            {
                if (response.Contains(muteIdentifier))
                {
                    ParseMuteResponse(response);
                }
                else if (response.Contains(levelIdentifier))
                {
                    ParseLevelResponse(response);
                }
                else if (response.Contains(firmwareIdentifier))
                {
                    ParseFirmwareResponse(response);
                }
                else if (response.Contains(serialNumberIdentifier))
                {
                    ParseSerialNumberResponse(response);
                }
                else if (response.Contains(ipIdentifier))
                {
                    ParseIpAddressResponse(response);
                }
                else
                {

                }
            }
            catch (Exception ex)
            {
                this.LogError(ex, "Caught an exception parsing: {0}", response);
            }
        }

        private void ParseMuteResponse(string response)
        {
            // < REP xx AUDIO_MUTE ON >
            var parts = response.Split(new[] {' '});
            var channelId = Convert.ToInt32(parts[2]);
            var channelEnum = (ShureP300ChannelEnum)channelId;

            ShureDspFader fader;
            if (_controlPoints.TryGetValue(channelEnum, out fader))
            {
                fader.VolumeIsMuted = response.Contains("ON");
                this.LogVerbose("Parse mute response channel enum:{0} value:{1}", channelEnum, fader.VolumeIsMuted);
            }
            else
            {
                this.LogDebug("Could not find fader with enum:{0}", channelEnum);
            }
        }

        private void ParseLevelResponse(string response)
        {
            // < REP xx AUDIO_GAIN_HI_RES yyyy >
            var parts = response.Split(new[] { ' ' });
            var channelId = Convert.ToInt32(parts[2]);
            var channelEnum = (ShureP300ChannelEnum)channelId;

            ShureDspFader fader;
            if (_controlPoints.TryGetValue(channelEnum, out fader))
            {
                var volume = Convert.ToInt16(parts[4]);
                this.LogVerbose("Parse level response channel:{0} volume:{1}", channelId, volume);
                var scaledVolume = MapVolume(volume);
                this.LogVerbose("Parse level response channel:{0} scaled volume:{1}", channelId, scaledVolume);
                fader.CurrentLevel = scaledVolume;
            }
            else
            {
                this.LogDebug("Could not find fader with enum:{0}", channelEnum);
            }
        }

        private void ParseFirmwareResponse(string response)
        {
            // < REP FW_VER {yyyyyyyyyyyyyyyyyy} >

            var shouldUpdate = false;

            try
            {
                var parts = response.Split(new[] {' '});
                var firmware = parts[3];
                var oldDeviceInfo = _currentDeviceInfo;
                _currentDeviceInfo = oldDeviceInfo.WithFirmware(firmware);
                shouldUpdate = !ReferenceEquals(oldDeviceInfo, _currentDeviceInfo);
            }
            catch (Exception ex)
            {
                this.LogError(ex, "Caught an exception parsing FW");
            }

            if (!shouldUpdate)
                return;

            OnDeviceInfoChanged(_currentDeviceInfo);
        }

        private void ParseSerialNumberResponse(string response)
        {
            // < REP SERIAL_NUM {yyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyy} >

            var shouldUpdate = false;

            try
            {
                var parts = response.Split(new[] { ' ' });
                var serialNumber = parts[3];
                var oldDeviceInfo = _currentDeviceInfo;
                _currentDeviceInfo = oldDeviceInfo.WithSerialNumber(serialNumber);
                shouldUpdate = !ReferenceEquals(oldDeviceInfo, _currentDeviceInfo);
            }
            catch (Exception ex)
            {
                this.LogError(ex, "Caught an exception parsing SN");
            }

            if (!shouldUpdate)
                return;

            OnDeviceInfoChanged(_currentDeviceInfo);
        }

        private void ParseIpAddressResponse(string response)
        {
            // < REP IP_ADDR_NET_AUDIO_PRIMARY {yyyyyyyyyyyyyyy} >

            var shouldUpdate = false;

            try
            {
                var parts = response.Split(new[] { ' ' });
                var ipAddress = parts[3];
                var oldDeviceInfo = _currentDeviceInfo;
                _currentDeviceInfo = oldDeviceInfo.WithIpAddress(ipAddress);
                shouldUpdate = !ReferenceEquals(oldDeviceInfo, _currentDeviceInfo);
            }
            catch (Exception ex)
            {
                this.LogError(ex, "Caught an exception parsing IP");
            }

            if (!shouldUpdate)
                return;

            OnDeviceInfoChanged(_currentDeviceInfo);
        }

        public void SendText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;

            var textToSend = text.Trim();
            _comms.SendText(textToSend);
        }

        /// <summary>
        /// Recalls a preset by key or name (case-insensitive), e.g. "PRESET 01"
        /// </summary>
        /// <param name="key">Preset key or name</param>
        public void RecallPreset(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                this.LogWarning("Couldn't find preset name:{0}", key);
                return;
            }

            var presetKey = key.Trim();

            IKeyName preset;
            if (!Presets.TryGetValue(presetKey, out preset))
            {
                preset = Presets.Values.FirstOrDefault(p =>
                    presetKey.Equals(p.Key, StringComparison.OrdinalIgnoreCase) ||
                    presetKey.Equals(p.Name, StringComparison.OrdinalIgnoreCase));
            }

            if (preset == null)
            {
                this.LogWarning("Couldn't find preset name:{0}", key);
                return;
            }

            // < SET PRESET nn >
            const string commandTempate = "< SET {0} >";
            var command = string.Format(commandTempate, preset.Key);
            SendText(command);
        }

        public void TestVolume(string volume)
        {
            try
            {
                var testLevel = Convert.ToUInt16(volume);
                var fader = _controlPoints[ShureP300ChannelEnum.AnalogOutput1];
                fader.SetVolume(testLevel);
            }
            catch (Exception ex)
            {
                this.LogError(ex, "Caught an exception testing volume");
            }
        }

        public Dictionary<string, IKeyName> Presets { get; private set; }
        public StatusMonitorBase CommunicationMonitor { get; private set; }

        public BoolFeedback IsOnline
        {
             get { return CommunicationMonitor.IsOnlineFeedback; }
        }

        public FeedbackCollection<PepperDash.Essentials.Core.Feedback> Feedbacks { get; private set; }

        public void UpdateDeviceInfo()
        {
            SendText("< GET SERIAL_NUM >");
            SendText("< GET FW_VER >");
            SendText("< GET IP_ADDR_NET_AUDIO_PRIMARY >");
        }

        public DeviceInfo DeviceInfo
        {
            get
            {
                return _currentDeviceInfo;
            }
        }

        public event DeviceInfoChangeHandler DeviceInfoChanged;

        private void OnDeviceInfoChanged(DeviceInfo deviceInfo)
        {
            var handler = DeviceInfoChanged;
            if (handler != null)
                handler(this, new DeviceInfoEventArgs { DeviceInfo = deviceInfo });
        }
    }
}

