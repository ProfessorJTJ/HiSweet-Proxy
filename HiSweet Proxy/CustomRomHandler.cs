using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms.VisualStyles;
using Titanium.Web.Proxy.EventArguments;
using Titanium.Web.Proxy.Models;

namespace HiSweet_Proxy
{
    internal class CustomRomHandler
    {
#pragma warning disable CS8600, CS8601, CS8602, CS8604
        private static string[] Parsev2Package(JArray data)
        {
            string[]? regionData = data[1]?.Value<string>()?.Split(" - ");
            if (regionData == null)
                regionData = new string[] { "", "" };

            string intercept = "0";
            if (data.Count > 6)
                intercept = data[6].Value<string>();

            return new string[]
            {
                data[0].Value<string>(),
                regionData[0],
                regionData[1],
                data[3][0][0].Value<string>(),
                data[3][0][1].Value<string>(),
                data[3][0][2].Value<string>(),
                data[2][0].Value<string>(),
                data[2][1].Value<string>(),
                data[2][2].Value<string>(),
                data[4].Value<string>(),
                data[5].Value<string>(),
                intercept
            };
        }
#pragma warning restore CS8600, CS8601, CS8602, CS8604

        public static async Task SetRomv2(SessionEventArgs content)
        {
            if (content.HttpClient.Request.HasBody)
            {
                try
                {
                    string rsep = Decompressor.DeCompress(await content.GetRequestBodyAsString());
                    var headers = new Dictionary<string, HttpHeader>
                    {
                        ["Access-Control-Allow-Origin"] = new("Access-Control-Allow-Origin", content.HttpClient.Request.Headers.Headers["Origin"].Value),
                        ["Content-Type"] = new("Content-Type", "text/plain")
                    };
                    content.Ok("OK", headers);

                    var packageInfo = Parsev2Package(JArray.Parse(rsep));
                    customPackages = new PackagesInfo()
                    {
                        deviceModel = packageInfo[0],
                        regionCode = packageInfo[1],
                        regionName = packageInfo[2],
                        basePackage = packageInfo[3],
                        custPackage = packageInfo[4],
                        preloadPackage = packageInfo[5],                  
                        targetbasePackage = packageInfo[6],
                        targetcustPackage = packageInfo[7],
                        targetpreloadPackage = packageInfo[8],
                        UpdateMethod = int.Parse(packageInfo[9]),
                        UpdateType = int.Parse(packageInfo[10]),
                        Intercept = int.Parse(packageInfo[11])
                    };

                    packagesChanged = true;
                }
                catch (Exception exc)
                {
                    ExceptionLogger.RegisterException(exc);
                }
                //["CDY-N29B","C636 - hw-spcseas",["CDY-LGRP2-OVS 102.0.0.290","CDY-N29B-CUST 102.0.0.3(C636)","CDY-N29B-PRELOAD 102.0.0.4(C636R1)"],[["CDY-LGRP2-OVS 102.0.0.266","CDY-N29B-CUST 102.0.0.3(C636)","CDY-N29B-PRELOAD 102.0.0.4(C636R1)"]],2,1]
            }
        }

        public class PackagesInfo
        {
            public required string deviceModel;
            public required string regionCode;
            public required string regionName;
            public required string basePackage;
            public required string preloadPackage;
            public required string custPackage;

            public required string targetbasePackage;
            public required string targetpreloadPackage;
            public required string targetcustPackage;

            public int Intercept = 0; /* upgrade OR full(hfull_switch) = 0
                                    * recovery OR full_recovery = 1
                                    * rollback OR full_back = 2
                                    */

            public required int UpdateMethod, // /BL/v1 or /sp_ard_common/v2
                       UpdateType; /* upgrade OR full(hfull_switch) = 0
                                    * recovery OR full_recovery = 1
                                    * rollback OR full_back = 2
                                    */

            public PackagesInfo()
            {

            }

            public override string ToString()
            {
                return new JArray(
                    deviceModel,
                    regionCode,
                    regionName,
                    basePackage,
                    preloadPackage,
                    custPackage,
                    targetbasePackage,
                    targetpreloadPackage,
                    targetcustPackage,
                    UpdateMethod,
                    UpdateType,
                    Intercept
                ).ToString(Newtonsoft.Json.Formatting.None);
            }

            public JArray ToArray()
            {
                return new JArray(
                    deviceModel,
                    regionCode,
                    regionName,
                    basePackage,
                    preloadPackage,
                    custPackage,
                    targetbasePackage,
                    targetpreloadPackage,
                    targetcustPackage,
                    UpdateMethod,
                    UpdateType,
                    Intercept
                );
            }

            public bool IsValid()
            {
                return !string.IsNullOrWhiteSpace(deviceModel) &&
                !string.IsNullOrWhiteSpace(regionCode) &&
                !string.IsNullOrWhiteSpace(regionName) &&
                !string.IsNullOrWhiteSpace(basePackage) &&
                !string.IsNullOrWhiteSpace(custPackage) &&
                !string.IsNullOrWhiteSpace(preloadPackage);
            }
        }

        public static PackagesInfo? customPackages = null;
        
        private static bool packagesChanged = false;

        public static JArray GetCustomRomDetails()
        {
            JArray jArray = new JArray();
            jArray.Add(HTTP_Requests_Logger.LogType.CustomRomLog);

            if (customPackages == null)
            {
                jArray.Add(0); // nothing left
                return jArray;
            }
            
            if (packagesChanged)
            {
                jArray.Add(1);
                jArray.Add(customPackages.ToArray());
                packagesChanged = false;
            }
            else
            {
                jArray.Add(2);
            }

            return jArray;
        }

#pragma warning disable CS8601 // Dereference of a possibly null reference.
        public static void SetPanelCustomRom(string json)
        {
            try
            {
                JArray panelData = JArray.Parse(json);

                if (panelData.Count < 8)
                {
                    customPackages = null;
                    return;
                }

                string[]? regionData = panelData[1]?.Value<string>()?.Split(" - ");
                if (regionData == null)
                    regionData = new string[] { "", "" };

                customPackages = new PackagesInfo()
                {
                    deviceModel = panelData[0].Value<string>(),
                    regionCode = regionData[0],
                    regionName = regionData[1],
                    basePackage = panelData[2].Value<string>(),
                    targetbasePackage = panelData[2].Value<string>(),
                    custPackage = panelData[3].Value<string>(),
                    targetcustPackage = panelData[3].Value<string>(),
                    preloadPackage = panelData[4].Value<string>(),
                    targetpreloadPackage = panelData[4].Value<string>(),
                    UpdateMethod = panelData[5].Value<int>(),
                    UpdateType = panelData[6].Value<int>(),
                    Intercept = panelData[7].Value<int>()
                };
            }
            catch (Exception exc)
            {
                ExceptionLogger.RegisterException(exc);
            }
        }
#pragma warning restore CS8601 // Dereference of a possibly null reference.

#pragma warning disable CS8602 // Dereference of a possibly null reference.
        public static async Task Apply_Custom_Rom(SessionEventArgs session)
        {
            if (customPackages == null || !customPackages.IsValid()) // custom pacakge is not set
                return;

            string sessionURL = session.HttpClient.Request.Url;

            if (!sessionURL.Contains("sp_ard_common") && !sessionURL.Contains("/BL/v1/") && !sessionURL.Contains("blversion/v1"))
                return;

            if (!session.HttpClient.Request.HasBody)
                return;

            await ClientDeviceHandler.ParseUserDevice(session);

            if (sessionURL.Contains("hihonorcloud"))
            {
                await Honor_CustomRomHandler.Apply_Custom_Rom(session, customPackages);
                return;
            }

            try
            {
                string requestBody = await session.GetRequestBodyAsString();

                JObject obj = JObject.Parse(requestBody);

                if (obj["commonRules"] == null)
                    return;

                if (customPackages.Intercept == 2) // Intercept Roll Back
                {
                    if (obj["commonRules"]["PackageType"]?.Value<string>() != "full_back" &&
                        obj["commonRules"]["updateAction"]?.Value<string>() != "rollback")
                        return;
                }
                else if (customPackages.Intercept == 1) // Intercept Recovery
                {
                    if (obj["commonRules"]["PackageType"]?.Value<string>() != "full_recovery" &&
                        obj["commonRules"]["updateAction"]?.Value<string>() != "recovery")
                        return;
                }
                else if (customPackages.Intercept == 0) // Intercept Upgrade
                {
                    if (obj["commonRules"]["PackageType"]?.Value<string>() != "full" && obj["commonRules"]["PackageType"]?.Value<string>() != "hfull_switch" &&
                        obj["commonRules"]["updateAction"]?.Value<string>() != "upgrade")
                        return;
                }

                if (customPackages.UpdateMethod == 2 && obj["commonRules"]["updateAction"] == null) // specifically stating that update is /BL/v1/
                    return;
                else if (customPackages.UpdateMethod == 1 && obj["commonRules"]["updateAction"] != null) // specifically stating that update is /sp_ard_common/v2
                    return;

                if (sessionURL.Contains("sp_ard_common") && sessionURL.Contains("latest=true"))
                {
                    session.HttpClient.Request.Url = sessionURL.Replace("latest=true", "latest=false");
                    session.UserData = new TitaniumHandler.CustomUserData()
                    {
                        is_V1_Applied = true
                    };
                }

                if (obj["bootASI"] != null)
                    obj.Remove("bootASI");

                string[] osType = new string[] { "upgrade", "full" };

                if (customPackages.UpdateType == 1)
                    osType = new string[] { "recovery", "full_recovery" };
                else if (customPackages.UpdateType == 2)
                    osType = new string[] { "rollback", "full_back" };

                if (obj["commonRules"]["PackageType"] != null)
                {
                    obj["commonRules"]["PackageType"] = osType[1];

                    // authVendor
                    string appendix = "";
                    if (obj["authVendor"]?.Value<string>().EndsWith(':') == true)
                        appendix = ":";
                    obj["authVendor"] = customPackages.deviceModel + "-" + customPackages.regionName + appendix;
                    // 

                    obj["commonRules"]["DeviceName"] = customPackages.deviceModel;
                    obj["commonRules"]["VendorCountry"] = customPackages.regionName;
                    obj["commonRules"]["C_Version"] = customPackages.regionCode;

                    string basepkg = customPackages.basePackage, custpkg = customPackages.custPackage, preloadpkg = customPackages.preloadPackage;

                    if (basepkg.Contains('_'))               
                        obj["commonRules"]["productbaseversion"] = basepkg.Substring(0, basepkg.IndexOf('_'));
                    else
                        obj["commonRules"]["productbaseversion"] = basepkg;


                    obj["versionPackageRules"][0]["rules"]["FirmWare"] = basepkg;
                    obj["versionPackageRules"][1]["rules"]["FirmWare"] = custpkg;
                    obj["versionPackageRules"][2]["rules"]["FirmWare"] = preloadpkg;
                }
                else
                {
                    session.HttpClient.Request.Headers.RemoveHeader("x-devModel");
                    session.HttpClient.Request.Headers.AddHeader("x-devModel", customPackages.deviceModel);

                    
                    obj["commonRules"]["updateAction"] = osType[0];
                    obj["commonRules"]["devModel"] = customPackages.deviceModel;
                    obj["commonRules"]["vendorCountry"] = customPackages.regionName.Replace('-', '_');

                    string basepkg = customPackages.basePackage, custpkg = customPackages.custPackage, preloadpkg = customPackages.preloadPackage;
                    if (basepkg.Contains("_") && custpkg.Contains("_") && preloadpkg.Contains("_"))
                    {
                        obj["commonRules"]["factoryProductVersion"] = basepkg.Substring(basepkg.IndexOf('_') + 1);

                        obj["versionPackageRules"][0]["versionNumber"] = basepkg.Substring(0, basepkg.IndexOf('_'));
                        obj["versionPackageRules"][1]["versionNumber"] = custpkg.Substring(0, custpkg.IndexOf('_'));
                        obj["versionPackageRules"][2]["versionNumber"] = preloadpkg.Substring(0, preloadpkg.IndexOf('_'));
                    }
                    else
                    {
                        obj["versionPackageRules"][0]["versionNumber"] = basepkg;
                        obj["versionPackageRules"][1]["versionNumber"] = custpkg;
                        obj["versionPackageRules"][2]["versionNumber"] = preloadpkg;
                    }   
                }

                session.SetRequestBodyString(obj.ToString(Newtonsoft.Json.Formatting.None));
            }
            catch (Exception exc)
            {
                ExceptionLogger.RegisterException(exc);
            }
        }
#pragma warning restore CS8602 // Dereference of a possibly null reference.

        public static async Task Fix_V1_Response(SessionEventArgs session)
        {
            if (!session.HttpClient.Response.HasBody)
                return;

            try
            {
                string responseJson = await session.GetResponseBodyAsString();

                JObject resp;
                using (var reader = new JsonTextReader(new StringReader(responseJson))
                { DateParseHandling = DateParseHandling.None })
                {
                    resp = JObject.Load(reader);
                }

                if (resp["versionPackageCheckResults"] is not JArray packages)
                    return;

                foreach (JToken package in packages)
                {
                    if (package["status"]?.Value<int>() != 0)
                        continue;

                    if (package["components"] is not JArray components || components.Count < 2)
                        continue;

                    JToken? lowest = components
                        .Where(c => c["versionID"] != null)
                        .OrderBy(c => c["versionID"]!.Value<long>())
                        .FirstOrDefault();

                    if (lowest != null)
                        package["components"] = new JArray(lowest);
                }

                session.SetResponseBodyString(resp.ToString(Formatting.None));
            }
            catch (Exception exc)
            {
                ExceptionLogger.RegisterException(exc);
            }
        }
    }
}
