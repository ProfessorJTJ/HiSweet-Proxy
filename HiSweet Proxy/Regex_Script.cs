using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Titanium.Web.Proxy.EventArguments;

namespace HiSweet_Proxy
{
    internal class Regex_Script
    {
        private enum FlowTarget
        {
            Outbound,
            Inbound
        }

        private enum ScriptTarget
        {
            Url,
            Body,
            Header
        }

        private enum PatternAction
        {
            Match,
            Replace
        }

        private static int scriptLength = 0;
        
        class Pattern
        {
            public required FlowTarget flowTarget;
            public required ScriptTarget Target;
            public required PatternAction Patternaction;
            public required string _Pattern, _Replacer;
        }

        class RegexScript
        {
            public List<Pattern> outPatterns = new List<Pattern>();

            public List<Pattern> inPatterns = new List<Pattern>();
        }


        private static RegexScript _regexScript = new RegexScript();

        public static bool ParseScript(string script)
        {
            scriptLength = script.Length;

            lock (_regexScript)
            {
                _regexScript.inPatterns.Clear();
                _regexScript.outPatterns.Clear();

                if (script.Length == 0)
                    return true;

                try
                {
                    JObject patternScript = JObject.Parse(script);

                    JArray? scripts = patternScript["scripts"]?.Value<JArray>();

                    if (scripts == null)
                        return false;

                    for (int i = 0; i < scripts.Count; i++)
                    {
                        Parse_Script(scripts[i]);
                    }
                }
                catch(Exception exc)
                {
                    ExceptionLogger.RegisterException(exc, false);
                    return false;
                }
                return _regexScript.inPatterns.Count > 0 || _regexScript.outPatterns.Count > 0;
            }   
        }

        public static JArray GetRegexStatus()
        {
            JArray jArray = new JArray();
            jArray.Add(HTTP_Requests_Logger.LogType.RegexStatus);
            jArray.Add(scriptLength);
            return jArray;
        }

        private static void Parse_Script(JToken script)
        {
            List<Pattern>? targetList;

            string? scripttarget = script["type"]?.Value<string>();

            FlowTarget flowTarget = FlowTarget.Inbound;

            if (scripttarget == "out") {
                targetList = _regexScript.outPatterns;
                flowTarget = FlowTarget.Outbound;
            }
            else if (scripttarget == "in") {
                targetList = _regexScript.inPatterns;
                flowTarget = FlowTarget.Inbound;
            }
            else
                return;

            JArray? patterns = script["patters"]?.Value<JArray>();
            if (patterns == null)
                return;


            for (int i = 0; i < patterns.Count; i++)
            {
                JToken pattern = patterns[i];

                string? pattern_Target = pattern["target"]?.Value<string>()?.ToLower();
                if (string.IsNullOrEmpty(pattern_Target))
                    continue;

                ScriptTarget scriptTarget = ScriptTarget.Url;
                if (pattern_Target == "url")
                    scriptTarget = ScriptTarget.Url;
                else if (pattern_Target == "header")
                    scriptTarget = ScriptTarget.Header;
                else if (pattern_Target == "body")
                    scriptTarget = ScriptTarget.Body;
                else
                    continue;

                string? pattern_Action = pattern["action"]?.Value<string>()?.ToLower();
                if (string.IsNullOrEmpty(pattern_Action))
                    continue;

                PatternAction patternType = PatternAction.Match;
                if (pattern_Action == "match")
                    patternType = PatternAction.Match;
                else if (pattern_Action == "replace")
                    patternType = PatternAction.Replace;
                else
                    continue;

                if (scriptTarget == ScriptTarget.Url && patternType == PatternAction.Replace) // targetting url and trying to replace?
                    continue;

                if (scriptTarget == ScriptTarget.Header && patternType == PatternAction.Match) // targetting header and trying to match?
                    continue;

                string? pattern_Pattern = pattern["pattern"]?.Value<string>();
                if (string.IsNullOrEmpty(pattern_Pattern) || !IsValidRegex(pattern_Pattern))
                    continue;

                string? pattern_Replace = pattern["replace"]?.Value<string>();
                if (patternType == PatternAction.Match)
                {
                    pattern_Replace = "";
                }
                else
                {
                    if (string.IsNullOrEmpty(pattern_Replace) || !IsValidRegex(pattern_Replace))
                        continue;
                }

                targetList.Add(new Pattern()
                {
                    flowTarget = flowTarget, // in or out
                    Target = scriptTarget, // url, body, header
                    Patternaction = patternType, // match or replace
                    _Pattern = pattern_Pattern, // regex pattern
                    _Replacer = pattern_Replace
                });
            }
        }

        public static async Task Apply_Regex(SessionEventArgs session, bool inbound = false)
        {
            try
            {           
                List<Pattern>? patterns = null;
                
                lock(_regexScript)
                {
                    if (inbound && _regexScript.inPatterns.Count == 0)
                        return;

                    if (!inbound && _regexScript.outPatterns.Count == 0)
                        return;

                    patterns = inbound ? _regexScript.inPatterns.ToList() : _regexScript.outPatterns.ToList();
                }

                string sessionURL = session.HttpClient.Request.Url;

                var urlMatches = patterns.FindAll(t =>
                {
                    return t.Target == ScriptTarget.Url;
                });

                for (int i = 0; i < urlMatches.Count; i++) // URL Match
                {
                    if (!Regex.IsMatch(sessionURL, urlMatches[i]._Pattern))
                        return;
                }

                // Body Matches
                var bodyMatches = patterns.FindAll(t =>
                {
                    return t.Target == ScriptTarget.Body && t.Patternaction == PatternAction.Match;
                });

                string? requestBody = null;

                if (bodyMatches.Count > 0)
                {
                    requestBody = inbound ? (await session.GetResponseBodyAsString()) : (await session.GetRequestBodyAsString());

                    for (int i = 0; i < bodyMatches.Count; i++) // Body Match
                    {
                        if (!Regex.IsMatch(requestBody, bodyMatches[i]._Pattern))
                            return;
                    }
                }

                // Replace headers value
                var headersReplace = patterns.FindAll(t =>
                {
                    return t.Target == ScriptTarget.Header;
                });

                if (headersReplace.Count > 0) // got headers
                {
                    var httpheaders = inbound ? session.HttpClient.Response.Headers.GetAllHeaders().ToList() : session.HttpClient.Request.Headers.GetAllHeaders().ToList(); // list headers

                    for (int i = 0; i < httpheaders.Count; i++) // loop headers
                    {
                        string headerName = httpheaders[i].Name;

                        foreach (Pattern headerPattern in headersReplace) // loop patterns
                        {
                            if (Regex.IsMatch(headerName, headerPattern._Pattern)) // pattern match header
                            {
                                if (!inbound)
                                {
                                    session.HttpClient.Request.Headers.RemoveHeader(headerName);
                                    session.HttpClient.Request.Headers.AddHeader(headerName, headerPattern._Replacer);
                                }
                                else
                                {
                                    session.HttpClient.Response.Headers.RemoveHeader(headerName);
                                    session.HttpClient.Response.Headers.AddHeader(headerName, headerPattern._Replacer);
                                }
                                break;
                            }
                        }
                    }
                }

                var bodyReplace = patterns.FindAll(t =>
                {
                    return t.Target == ScriptTarget.Body && t.Patternaction == PatternAction.Replace;
                });

                if (bodyReplace.Count == 0)
                    return;

                if (requestBody == null)
                    requestBody = inbound ? (await session.GetResponseBodyAsString()) : (await session.GetRequestBodyAsString());

                for (int i = 0; i < bodyReplace.Count; i++) // Body Replace
                {
                    requestBody = Regex.Replace(requestBody, bodyReplace[i]._Pattern, bodyReplace[i]._Replacer);
                }

                if (inbound)
                {
                    session.SetResponseBodyString(requestBody);
                }
                else
                {
                    session.SetRequestBodyString(requestBody);
                }
            }
            catch (Exception exc)
            {
                ExceptionLogger.RegisterException(exc);
            }
        }

        private static bool IsValidRegex(string pattern)
        {
            try
            {
                _ = new Regex(pattern);
                return true;
            }
            catch (Exception exc)
            {          
                ExceptionLogger.RegisterException(exc);
                return false;
            }
        }
    }
}
