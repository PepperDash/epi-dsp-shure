![PepperDash Essentials Pluign Logo](/images/essentials-plugin-blue.png)

![PepperDash Essentials](https://img.shields.io/badge/PepperDash%20Essentials-≥%20v2.42.4-blue)
![.NET](https://img.shields.io/badge/.NET%20Framework-4.7.2-512BD4)
![Crestron](https://img.shields.io/badge/Crestron-4--Series-lightgrey)
![License](https://img.shields.io/badge/license-MIT-green)

# Shure P300 DSP Essentials Plugin

## License

Provided under MIT license

## Overview

Essentials plugin for the Shure P300 audio conferencing processor, controlled over TCP (port 2202). It provides a level/mute fader for each P300 channel, preset recall, communication monitoring and device info (firmware, serial number, IP address).

## Requirements

- PepperDash Essentials v2 (2.42.4 or later), running on a Crestron 4-Series processor
- The plugin targets .NET Framework 4.7.2. 3-Series processors and Essentials v1 are no longer supported; use the v1.x release for those.

## Installation

Load the `.cplz` from the release assets into the program's plugins folder (`/user/program1/plugins` on a processor) and restart the program.

## Device Configuration

See [Config Example](#config-example) under Plugin Documentation. Set `tcpSshProperties.address` to the P300 IP address; the P300 control port is 2202.

## Fader Keys

The following fader keys are automatically built for the fixed architecture DSP.

>[!NOTE]
>Faders will be prefixed with the plugin device `{key}-`

```c#
dsp-1-AecReference
dsp-1-AnalogInput11
dsp-1-AnalogInput12
dsp-1-AnalogOutput1
dsp-1-AnalogOutput2
dsp-1-AutomixerOutput
dsp-1-DanteInput09
dsp-1-DanteInput10
dsp-1-DanteMicInput01
dsp-1-DanteMicInput02
dsp-1-DanteMicInput03
dsp-1-DanteMicInput04
dsp-1-DanteMicInput05
dsp-1-DanteMicInput06
dsp-1-DanteMicInput07
dsp-1-DanteMicInput08
dsp-1-DanteOutput1
dsp-1-DanteOutput2
dsp-1-MobileInput
dsp-1-MobileOutput
dsp-1-UsbInput
dsp-1-UsbOutput

```

## Presets

The plugin exposes the ten P300 presets as `PRESET 01` through `PRESET 10` (`IDspPresets`). Recall a preset by key or name, case-insensitive. Recalling `PRESET 01` sends `< SET PRESET 01 >`.

## Console Commands

| Command | Description |
| ------- | ----------- |
| `{key}PRESET <preset>` | Recalls a preset, e.g. `dsp-1PRESET PRESET 01` |
| `{key}VOLUME <0-65535>` | Sets the level of `AnalogOutput1` (test command) |

## Plugin Documentation

The sections below are generated from the source code by `pd-readme`. To refresh them, run `dotnet msbuild -t:UpdateReadmeDocs` from the repo root, review the diff and commit it.

<!-- START Minimum Essentials Framework Versions -->
### Minimum Essentials Framework Versions

- 2.42.4
<!-- END Minimum Essentials Framework Versions -->

<!-- START Config Example -->
### Config Example

```json
{
    "key": "device-1",
    "name": "Example Device",
    "type": "shurep300",
    "group": "pluginDevices",
    "properties": {
        "control": {
            "method": "tcpIp",
            "endOfLineString": "\n",
            "deviceReadyResponsePattern": "",
            "tcpSshProperties": {
                "address": "192.168.1.100",
                "port": 2202,
                "username": "",
                "password": "",
                "autoReconnect": true,
                "autoReconnectIntervalMs": 5000
            }
        }
    }
}
```
<!-- END Config Example -->

<!-- START Supported Types -->
### Supported Types

- shurep300
<!-- END Supported Types -->

<!-- START Join Maps -->
<!-- SKIP -->
### Join Maps

Hand-maintained: joins 99 are added at runtime, so the generator can't see them. Join numbers are relative to the bridge join start.

#### Digitals

| Join | Type (RW) | Description |
| --- | --- | --- |
| 1 | R | Is Online |
| 99 | R | IP Address Change Feedback (pulsed after `SetIpAddress` writes the new address to the config) |

#### Serials

| Join | Type (RW) | Description |
| --- | --- | --- |
| 1 | R | Device Name |
| 99 | W | Set device IP Address (written to the config; restart Essentials to apply) |
<!-- END Join Maps -->

<!-- START Base Classes -->
### Base Classes

- DspBase
- DspControlPoint
<!-- END Base Classes -->

<!-- START Interfaces Implemented -->
### Interfaces

- IDspPresets
- ICommunicationMonitor
- IDeviceInfoProvider
- IOnline
- IHasFeedback
- IBridgeAdvanced
- IKeyed
- IBasicVolumeWithFeedback
- IKeyName
<!-- END Interfaces Implemented -->

<!-- START Public Methods -->
### Public Methods

- public void LinkToApi(BasicTriList trilist, uint joinStart, string joinMapKey, EiscApiAdvanced bridge)
- public void ParseResponse(string response)
- public void SendText(string text)
- public void RecallPreset(string key)
- public void TestVolume(string volume)
- public void UpdateDeviceInfo()
- public void VolumeUp(bool pressRelease)
- public void VolumeDown(bool pressRelease)
- public void MuteToggle()
- public void MuteOn()
- public void MuteOff()
- public void SetVolume(ushort level)
<!-- END Public Methods -->

<!-- START Bool Feedbacks -->
### Bool Feedbacks

- IpChangeFeedback
- IsOnline
- MuteFeedback
<!-- END Bool Feedbacks -->

<!-- START Int Feedbacks -->
### Int Feedbacks

- VolumeLevelFeedback
<!-- END Int Feedbacks -->

<!-- START String Feedbacks -->
<!-- SKIP -->
<!-- END String Feedbacks -->
