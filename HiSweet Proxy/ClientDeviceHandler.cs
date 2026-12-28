using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Text;
using Titanium.Web.Proxy.EventArguments;

namespace HiSweet_Proxy
{
    internal class ClientDeviceHandler
    {

        public static async Task ParseUserDevice(SessionEventArgs session)
        {
            if (!session.HttpClient.Request.Url.Contains("sp_ard_common"))
                return;

            try
            {
                string requestBody = await session.GetRequestBodyAsString();
                JObject obj = JObject.Parse(requestBody);

                lock(_deviceInfo)
                {
                    if (obj["commonRules"] == null)
                    {
                        _deviceInfo.Clear();
                        return;
                    }

                    string?
                        deviceModel = obj["commonRules"]?["DeviceName"]?.Value<string>(),
                        regionCode = obj["commonRules"]?["C_Version"]?.Value<string>(),
                        regionName = obj["commonRules"]?["VendorCountry"]?.Value<string>(),
                        baseVersion = obj["commonRules"]?["productbaseversion"]?.Value<string>();

                    if (deviceModel == null || regionCode == null || regionName == null || baseVersion == null)
                    {
                        _deviceInfo.Clear();
                        return;
                    }

                    _deviceInfo.Clear();
                    _deviceInfo.Add(deviceModel);
                    _deviceInfo.Add(regionCode + " - " + regionName);
                    _deviceInfo.Add(baseVersion);
                }            
            }
            catch(Exception exc)
            {
                ExceptionLogger.RegisterException(exc);
            }
        }

        public static JArray _deviceInfo = new JArray(); // [model, region, certified, base model]

        public static JArray? GetClientDeviceModel()
        {
            lock(_deviceInfo)
            {
                if (_deviceInfo.Count > 0)
                {
                    JArray jArray = new JArray();
                    jArray.Add(HTTP_Requests_Logger.LogType.DeviceLog);
                    jArray.Add(_deviceInfo);

                    return jArray;
                }
            }           

            return null;
        }
    }
}
