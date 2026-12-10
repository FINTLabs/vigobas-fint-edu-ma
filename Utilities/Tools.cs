// VIGOBAS Identity Management System 
//  Copyright (C) 2022  Vigo IKS 
//  
//  Documentation - visit https://vigobas.vigoiks.no/ 
//  
//  This program is free software: you can redistribute it and/or modify 
//  it under the terms of the GNU Affero General Public License as 
//  published by the Free Software Foundation, either version 3 of the 
//  License, or (at your option) any later version. 
//  
//  This program is distributed in the hope that it will be useful, 
//  but WITHOUT ANY WARRANTY, without even the implied warranty of 
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the 
//  GNU Affero General Public License for more details. 
//  
//  You should have received a copy of the GNU Affero General Public License 
//  along with this program.  If not, see https://www.gnu.org/licenses/.

using FINT.Model.Felles.Kompleksedatatyper;
using FINT.Model.Resource;
using FINT.Model.Utdanning.Elev;
using HalClient.Net.Parser;
using Microsoft.MetadirectoryServices;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using Vigo.Bas.ManagementAgent.Log;
using static VigoBAS.FINT.Edu.Constants;

namespace VigoBAS.FINT.Edu.Utilities
{
    class Tools
    {
        public static string GetUriStringFromIdValue (string felleskomponentUri, string classPath, string idAttribute, string idValue)
        {
            string uriString = string.Empty;
            uriString = felleskomponentUri.TrimEnd('/')  + classPath + Delimiter.path + FintAttribute.organisasjonsId + Delimiter.path + idValue;
            return  NormalizeUri(uriString) ;
        }
        public static string GetIdValueFromLink(IEnumerable<ILinkObject> links)
        {
            string href = LinkToString(links);
            string idValue = href.Split('/').Last();

            return idValue;
        }
        public static string GetIdValueFromUri(string uri)
        {
            string idValue = uri.Split('/').Last();

            return Uri.UnescapeDataString(idValue);
        }
        public static string LinkToString(ILinkObject link)
        {
            var uriAsString = link.Href.ToString();
            var normalizedUri = NormalizeUri(uriAsString);
            return normalizedUri;
        }

        public static string LinkToString(IEnumerable<ILinkObject> links)
        {
            var uriAsString = string.Empty;
            var normalizedUri = string.Empty;
            var noOfLinks = links.Count();
            //if (noOfLinks > 1)
            //{
            //    var linksAsString = string.Empty;
            //    foreach (var link in links)
            //    {
            //        var linkString = link.Href.ToString();
            //        linksAsString += linkString + Delimiter.listDelimiter;
            //    }
            //    var message = "Found more than one link in self: " + linksAsString;
            //    Logger.Log.InfoFormat(message);   
            //}
            uriAsString = links.First().Href.ToString();
            normalizedUri = NormalizeUri(uriAsString);

            return normalizedUri;
        }
        public static string LinkToString(List<Link> links)
        {
            var uriAsString = string.Empty;
            var normalizedUri = string.Empty;
            var noOfLinks = links.Count();
            //if (noOfLinks > 1)
            //{
            //    var linksAsString = string.Empty;
            //    foreach (var link in links)
            //    {
            //        var linkString = link.Href.ToString();
            //        linksAsString += linkString + Delimiter.listDelimiter;
            //    }
            //    var message = "Found more than one link in self: " + linksAsString;
            //    Logger.Log.InfoFormat(message);   
            //}
            uriAsString = links.First().href;
            normalizedUri = NormalizeUri(uriAsString);

            return normalizedUri;
        }

        public static List<string>  LinksToStringList(IEnumerable<ILinkObject> links)
        {
            var linkList = new List<string>();

            foreach (ILinkObject link in links)
            {
                linkList.Add(LinkToString(link));
            }
            return linkList;
        }
        public static string NormalizeUri(string uri)
        {
            string pattern = @"(?<path>.*/)(.+)";
            string replacement = "${path}";
            var path = Regex.Replace(uri, pattern, replacement).ToLower();
            string pattern2 = @"(.*/)(?<id>.+)";
            string replacement2 = "${id}";
            var idValue = Regex.Replace(uri, pattern2, replacement2);
            var normalizedUri = path + idValue;
            return normalizedUri;
        }

        public static bool MembershipIsValid(string uriKey, IEmbeddedResourceObject membershipResource, int dayBeforeStudentStarts, int dayBeforeStudentEnds)
        {
            if (membershipResource.State.TryGetValue(FintAttribute.gyldighetsperiode, out IStateValue periodeValue))
            {
                return PeriodIsValid(periodeValue, dayBeforeStudentStarts, dayBeforeStudentEnds);
            }
            Logger.Log.DebugFormat("Medlemskap {0} has no gyldighetsperiode, therefore concidered valid", uriKey);
            return true;
        }

        public static bool PeriodIsValid(IStateValue stateValue, int daysBefore, int daysAhead)
        {
            bool periodIsValid = false;

            var compareDate = DateTime.Today;

            var period = GetPeriodFromStateValue(stateValue);             

            var periodStart = period.Start.Date.AddDays(-daysBefore);
            var periodSlutt = GetPeriodeSluttAsDate(period, infinityDate).AddDays(daysAhead);

            if (periodStart <= compareDate && compareDate <= periodSlutt )
            {
                periodIsValid = true;
            }
            else
            {
                Logger.Log.DebugFormat("Period starting {0} ending {1} is not considered valid", periodStart.ToString(), periodSlutt.ToString());
            }
            return periodIsValid;
        }

        public static bool PeriodIsValid(Periode period, int daysBefore, int daysAhead)
        {
            bool periodIsValid = false;
            var compareDate = DateTime.Today;
            var periodStart = period.Start.Date.AddDays(-daysBefore);
            var periodSlutt = GetPeriodeSluttAsDate(period, infinityDate).AddDays(daysAhead);

            if (periodStart <= compareDate && compareDate <= periodSlutt)
            {
                periodIsValid = true;
            }
            else
            {
                Logger.Log.DebugFormat("Period starting {0} ending {1} is not considered valid", periodStart.ToString(), periodSlutt.ToString());
            }
            return periodIsValid;
        }
        public static Periode GetPeriodeFromLinks(IEnumerable<ILinkObject> periodeLinks, Dictionary<string, Periode> periodeDictionary)
        {
            DateTime start = new DateTime();
            DateTime slutt = new DateTime();

            foreach (var link in periodeLinks)
            {
                var periodeUri = LinkToString(link);

                if (periodeDictionary.TryGetValue(periodeUri, out Periode periodeFound))
                {
                    var startFound = periodeFound.Start;
                    var sluttFound = (DateTime)periodeFound.Slutt;

                    if (start == DateTime.MinValue || startFound < start)
                    {
                        start = startFound;
                    }
                    if (sluttFound > slutt)
                    {
                        slutt = sluttFound;
                    }
                }
                else
                {
                    Logger.Log.Error($"Referenced termin/skolear {periodeUri} not found or is invalid");
                    return null;
                }
            }
            return new Periode() { Start = start, Slutt = slutt };
        }
        public static Periode GetPeriodeFromSkolearLink(IEnumerable<ILinkObject> skolearLink)
        {
            throw new NotImplementedException();
        }
        public static bool ExamgroupsShouldBeVisible(DateTime visibleFromDate, DateTime visibleToDate)
        {
            return (visibleFromDate <= DateTime.Today) && (DateTime.Today <= visibleToDate);
        }
        public static bool ExamgroupIsInVisiblePeriod(IStateValue stateValue, DateTime visibleFromDate, DateTime visibleToDate) 
        {
            var period = GetPeriodFromStateValue(stateValue);

            if (period==null)
            {
                return false;
            }
            var periodStart = period.Start;
            var periodSlutt = GetPeriodeSluttAsDate(period, infinityDate);

            return (visibleFromDate <= periodStart) && (periodSlutt <= visibleToDate);
        }
        public static string Decrypt(SecureString inStr)
        {
            IntPtr ptr = Marshal.SecureStringToBSTR(inStr);
            string decrString = Marshal.PtrToStringUni(ptr);
            return decrString;
        }

        public static string GetFintType(string fintUri)
        {
            var segments = fintUri.Split(Delimiter.path);
            var noOfSegments = segments.Length;
            var fintType = segments[noOfSegments - 3];

            return fintType;
        }

        public static string GetUriPathForClass(string uriString)
        {
            var uri = new Uri(uriString);
            var uriPath = uri.AbsolutePath;
            string pattern = @"(?<path>.*)(/.+/.+)";
            string replacement = "${path}";
            var result = Regex.Replace(uriPath, pattern, replacement);

            return result;
        }

        public static string GetAbsoluteUriForClass(string uriString)
        {
            var uri = new Uri(uriString);
            var uriPath = uri.AbsoluteUri;
            string pattern = @"(?<path>.*)(/.+/.+)";
            string replacement = "${path}";
            var result = Regex.Replace(uriPath, pattern, replacement);

            return result;
        }
        // <summary>
        /// The set of characters that are unreserved in RFC 2396 but are NOT unreserved in RFC 3986.
        /// </summary>
        private static readonly string[] UriRfc3986CharsToEscape = new[] { "!", "*", "'", "(", ")" };

        /// <summary>
        /// Escapes a string according to the URI data string rules given in RFC 3986.
        /// </summary>
        /// <param name="value">The value to escape.</param>
        /// <returns>The escaped value.</returns>
        /// <remarks>
        /// The <see cref="Uri.EscapeDataString"/> method is <i>supposed</i> to take on
        /// RFC 3986 behavior if certain elements are present in a .config file.  Even if this
        /// actually worked (which in my experiments it <i>doesn't</i>), we can't rely on every
        /// host actually having this configuration element present.
        /// </remarks>
        public static string EscapeUriDataStringRfc3986(string value)
        {
            // Start with RFC 2396 escaping by calling the .NET method to do the work.
            // This MAY sometimes exhibit RFC 3986 behavior (according to the documentation).
            // If it does, the escaping we do that follows it will be a no-op since the
            // characters we search for to replace can't possibly exist in the string.
            StringBuilder escaped = new StringBuilder(Uri.EscapeDataString(value));

            // Upgrade the escaping to RFC 3986, if necessary.
            for (int i = 0; i < UriRfc3986CharsToEscape.Length; i++)
            {
                escaped.Replace(UriRfc3986CharsToEscape[i], Uri.HexEscape(UriRfc3986CharsToEscape[i][0]));
            }

            // Return the fully-RFC3986-escaped string.
            return escaped.ToString();
        }
        private static Periode GetPeriodFromStateValue (IStateValue stateValue )
        {            ;
            if (stateValue.Type == "Array")
            {                
                var stateValueList = JsonConvert.DeserializeObject<List<Periode>>(stateValue.Value);

                if (stateValueList.Count() > 0)
                    return stateValueList.First();
                return null;
            }
                return JsonConvert.DeserializeObject<Periode>(stateValue.Value);
        }
        private static DateTime GetPeriodeSluttAsDate (Periode period, string infinityDate)
        {
            string sluttDateAsString = (period?.Slutt != null) ? period.Slutt.ToString() : infinityDate;

            return DateTime.Parse(sluttDateAsString).Date;
        }

        public static (DateTime? Start, DateTime? Slutt) GetElevGyldighetsperiode(List<ElevforholdResource> elevforholdList)
        {
            DateTime? earliestStart = null;
            DateTime? latestSlutt = null;

            foreach (var elevforhold in elevforholdList)
            {
                var periode = elevforhold.Gyldighetsperiode;

                if (periode != null)
                {
                    {
                        var start = periode.Start;
                        var slutt = periode?.Slutt;

                        // Find earliest start
                        if (!earliestStart.HasValue || start < earliestStart.Value)
                        {
                            earliestStart = start;
                        }

                        // Find latest slutt
                        if (!latestSlutt.HasValue || slutt > latestSlutt.Value)
                        {
                            latestSlutt = slutt;
                        }
                    }
                }                
            }
            return (earliestStart, latestSlutt);
        }
        public enum DataRetrievalStatus 
        {
            DownloadOK,
            FileReadOK,
            FileReadFailed
        }

        public static (string result, int dataRetrievalStatus) HandleRequestError(Uri uri, Exception ex, string filePath)
        {
            var message = ex?.Message;
            var exceptionType = ex?.GetType().ToString();
            var innerexception = ex?.InnerException?.Message;
            var errorMessage = $"Getting resource uri: {uri} failed with error type {exceptionType}. HTTP Message: {message}, Inner exception: {innerexception}";
            Logger.Log.Error(errorMessage);

            if (File.Exists(filePath))
            {
                Logger.Log.InfoFormat("Getting last saved response from file {0}", filePath);
                var result = GetDataFromFile(filePath);
                Logger.Log.DebugFormat("Finished getting last saved response from file {0}", filePath);
                return (result, (int)DataRetrievalStatus.FileReadOK);
            }

            Logger.Log.Error($"File {filePath} does not exist");
            return (null, (int)DataRetrievalStatus.FileReadFailed);
        }
        public static string GetFilePathLocalCache(string fileName)
        {
            string jsonFolder = MAUtils.MAFolder;
            string filePath = jsonFolder + "\\" + fileName + ".json";
            return filePath;
        }

        public static string GetDataFromFile(string filePath)
        {
            string result;

            using (StreamReader reader = new StreamReader(filePath))
            {
                result = reader.ReadToEnd();
            }
            return result;
        }
        public static void WriteDataToFile(string filePath, object dataObject)
        {
            using (StreamWriter file = File.CreateText(filePath))
            {
                JsonSerializer serializer = new JsonSerializer();
                serializer.Serialize(file, dataObject);
            }
        }

        public static (DateTime? Start, DateTime? Slutt) GetElevGyldighetsperiode(
            IEnumerable<IEmbeddedResourceObject> elevforholdList)
        {
            DateTime? earliestStart = null;
            DateTime? latestSlutt = null;

            foreach (var elevforhold in elevforholdList)
            {
                if (elevforhold.State.TryGetValue(FintAttribute.gyldighetsperiode, out IStateValue periodeValue))
                {
                    var periode = GetPeriodFromStateValue(periodeValue);
                    if (periode != null)
                    {
                        var start = periode.Start;
                        var slutt = GetPeriodeSluttAsDate(periode, infinityDate);

                        // Find earliest start
                        if (!earliestStart.HasValue || start < earliestStart.Value)
                        {
                            earliestStart = start;
                        }

                        // Find latest slutt
                        if (!latestSlutt.HasValue || slutt > latestSlutt.Value)
                        {
                            latestSlutt = slutt;
                        }
                    }
                }
            }

            return (earliestStart, latestSlutt);
        }
    }
}
