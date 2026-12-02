using Newtonsoft.Json;
using PepperDash.Core;

namespace PDT.Plugins.Shure.DSP
{
    /// <summary>
    /// Shure P300 device configuration properties
    /// </summary>
    public class ShureDspPropertiesConfig
    {
        /// <summary>
        /// Control (communication) properties. The P300 listens on TCP port 2202.
        /// </summary>
        /// <example>
        /// <code>
        /// "control": {
        ///     "method": "tcpIp",
        ///     "endOfLineString": "\n",
        ///     "deviceReadyResponsePattern": "",
        ///     "tcpSshProperties": {
        ///         "address": "192.168.1.100",
        ///         "port": 2202,
        ///         "username": "",
        ///         "password": "",
        ///         "autoReconnect": true,
        ///         "autoReconnectIntervalMs": 5000
        ///     }
        /// }
        /// </code>
        /// </example>
        [JsonProperty("control")]
        public ControlPropertiesConfig Control { get; set; }
    }
}
