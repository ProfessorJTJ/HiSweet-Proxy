using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Text;
using Titanium.Web.Proxy.EventArguments;

namespace HiSweet_Proxy
{
    internal class Honor_CustomRomHandler
    {
#pragma warning disable CS8602 // Dereference of a possibly null reference.
        public static async Task Apply_Custom_Rom(SessionEventArgs session, CustomRomHandler.PackagesInfo? customPackages)
        {
            if (!session.HttpClient.Request.Url.Contains("/blversion/v1/version/check"))
                return;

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

                if (obj["bootASI"] != null)
                    obj.Remove("bootASI");

                string[] osType = new string[] { "upgrade", "full" };

                if (customPackages.UpdateType == 1 || customPackages.UpdateType == 3)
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
    }
}
