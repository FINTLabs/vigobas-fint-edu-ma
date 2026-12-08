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
//  but WITHOUT ANY WARRANTY; without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//  GNU Affero General Public License for more details.
//
//  You should have received a copy of the GNU Affero General Public License
//  along with this program.  If not, see https://www.gnu.org/licenses/.

using HalClient.Net;
using HalClient.Net.Parser;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Vigo.Bas.ManagementAgent.Log;
using VigoBAS.FINT.Edu.Utilities;
using static VigoBAS.FINT.Edu.Constants;
using static VigoBAS.FINT.Edu.Utilities.Tools;

namespace VigoBAS.FINT.Edu
{
    internal sealed class FintApiDataProvider
    {
        private readonly string _cacheFolder;
        private readonly Func<int, Task> _delayAsync;

        public FintApiDataProvider(string cacheFolder, Func<int, Task> delayAsync = null)
        {
            _cacheFolder = cacheFolder;
            _delayAsync = delayAsync ?? Task.Delay;
        }

        public (Dictionary<string, IEmbeddedResourceObject> Resources, int DataRetrievalStatus) GetResources(
            string felleskomponentUri,
            List<string> uriPaths,
            IHalHttpClient client,
            bool useLocalCache,
            bool abortIfDownloadError,
            int pageSize,
            int maxRetries = 5,
            int initialDelayMilliseconds = 1000)
        {
            Logger.Log.Info("Get all resources started");
            if (useLocalCache)
            {
                Logger.Log.Info($"Parameter {Param.useLocalCache} is set to true. All resources are fetched from local cache");
            }

            var (responseList, dataRetrievalStatus) = GetDataAsync(
                felleskomponentUri,
                uriPaths,
                client,
                useLocalCache,
                abortIfDownloadError,
                pageSize,
                maxRetries,
                initialDelayMilliseconds).Result;

            Logger.Log.Info("Get all resources ended");
            var resources = new Dictionary<string, IEmbeddedResourceObject>();
            foreach (var response in responseList)
            {
                if (response != null && response.EmbeddedResources != null)
                {
                    foreach (var entry in response.EmbeddedResources)
                    {
                        if (entry.Links != null)
                        {
                            if (entry.Links.TryGetValue(ResourceLink.self, out IEnumerable<ILinkObject> selfLink))
                            {
                                var resourceUri = LinkToString(selfLink);
                                if (!resources.ContainsKey(resourceUri))
                                {
                                    resources.Add(resourceUri, entry);
                                }
                            }
                            else
                            {
                                var entryAsJson = JsonConvert.SerializeObject(entry);
                                Logger.Log.ErrorFormat("Resource with missing self link: {0}", entryAsJson);
                            }
                        }
                    }
                }
            }

            return (resources, dataRetrievalStatus);
        }

        private async Task<(HalJsonParseResult[], int)> GetDataAsync(
            string felleskomponentUri,
            List<string> uriPaths,
            IHalHttpClient client,
            bool useLocalCache,
            bool abortIfDownloadError,
            int pageSize,
            int maxRetries = 5,
            int initialDelayMilliseconds = 1000
            )
        {
            Logger.Log.Info("GetDataAsync started");

            IEnumerable<Task<(HalJsonParseResult, int)>> downloadTaskQuery =
                from uriPath in uriPaths
                select ProcessURLAsync(uriPath, felleskomponentUri, client, useLocalCache, abortIfDownloadError, pageSize, maxRetries, initialDelayMilliseconds);

            Task<(HalJsonParseResult, int)>[] downloadTasks = downloadTaskQuery.ToArray();
            (HalJsonParseResult parseResult, int dataRetrievalStatus)[] returnData = await Task.WhenAll(downloadTasks);
            HalJsonParseResult[] parseResults = returnData.Select(element => element.parseResult).ToArray();

            int aggregateStatus;
            if (returnData.All(element => element.dataRetrievalStatus == (int)DataRetrievalStatus.DownloadOK))
            {
                aggregateStatus = (int)DataRetrievalStatus.DownloadOK;
            }
            else if (returnData.Any(element => element.dataRetrievalStatus == (int)DataRetrievalStatus.FileReadFailed))
            {
                aggregateStatus = (int)DataRetrievalStatus.FileReadFailed;
            }
            else
            {
                aggregateStatus = (int)DataRetrievalStatus.FileReadOK;
            }

            Logger.Log.Info("GetDataAsync ended");
            return (parseResults, aggregateStatus);
        }

        private async Task<(HalJsonParseResult, int)> ProcessURLAsync(
            string uriPath,
            string felleskomponentUri,
            IHalHttpClient client,
            bool useLocalCache,
            bool abortIfDownloadError,
            int pageSize,
            int maxRetries = 5,
            int initialDelayMilliseconds = 1000
            )
        {
            HalJsonParseResult result = null;
            int dataRetrievalStatus = 0;

            string fileName = uriPath.Substring(1).Replace('/', '_');
            string filePath = Path.Combine(_cacheFolder, fileName + ".json");

            if (useLocalCache)
            {
                if (File.Exists(filePath))
                {
                    Logger.Log.InfoFormat("Getting last saved response from file {0}", filePath);
                    result = GetDataFromFile(filePath);
                }
                else
                {
                    Logger.Log.InfoFormat("File {0} does not exist, no previous responses has been saved to disk", filePath);
                }
            }
            else
            {
                string uriString = $"{felleskomponentUri}{uriPath}/?size={pageSize}";
                Uri uri = new Uri(uriString);
                Logger.Log.InfoFormat("Getting data from {0}", uriString);

                try
                {
                    List<HalJsonParseResult> allPages = new List<HalJsonParseResult>();
                    bool morePagesToRead = true;
                    int currentPage = 0;

                    while (morePagesToRead)
                    {
                        var httpResponse = await GetPageWithRetryAsync(client.HttpClient, uri, maxRetries, initialDelayMilliseconds);
                        Logger.Log.InfoFormat("Page {0} for {1} data returned. Parsing json response", currentPage + 1, uriPath);

                        var halJsonParser = new HalJsonParser();
                        var pageResult = halJsonParser.Parse(httpResponse);
                        if (pageResult != null)
                        {
                            allPages.Add(pageResult);
                            var nextPage = GetNextPage(pageResult.Links);
                            if (!string.IsNullOrEmpty(nextPage))
                            {
                                uri = new Uri(nextPage);
                                Logger.Log.Debug($"Next page url is: {nextPage}");
                            }
                            else
                            {
                                Logger.Log.Debug($"Finished reading data from {felleskomponentUri}{uriPath}");
                                morePagesToRead = false;
                            }
                        }
                        else
                        {
                            Logger.Log.ErrorFormat("Page {0} returned null result", currentPage);
                            break;
                        }

                        currentPage++;
                    }

                    if (allPages.Count > 0)
                    {
                        result = AggregatePagedResults(allPages);
                        int totalItems = GetTotalItems(result);
                        Logger.Log.InfoFormat("Successfully retrieved {0} pages with {1} total items", allPages.Count, totalItems);

                        if (totalItems > 0)
                        {
                            Logger.Log.InfoFormat("Writing aggregated response to file {0}", filePath);
                            WriteDataToFile(filePath, ConvertResultToJson(result));
                            Logger.Log.DebugFormat("Finished writing aggregated response to file {0}", filePath);
                        }
                    }
                    else
                    {
                        Logger.Log.Error($"Data from {uri} returned O items. Trying to get data from local cache instead");
                        if (File.Exists(filePath))
                        {
                            Logger.Log.InfoFormat("Getting last saved response from file {0}", filePath);
                            result = GetDataFromFile(filePath);
                            if (result != null)
                            {
                                Logger.Log.DebugFormat("Finished getting last saved response from file {0}", filePath);
                            }
                            else
                            {
                                Logger.Log.Error($"Reading from file {filePath} returned null");
                                dataRetrievalStatus = (int)DataRetrievalStatus.FileReadFailed;
                            }
                        }
                        else
                        {
                            Logger.Log.Error($"File {filePath} does not exist");
                            dataRetrievalStatus = (int)DataRetrievalStatus.FileReadFailed;
                        }
                    }
                }
                catch (HalHttpRequestException ex)
                {
                    (result, dataRetrievalStatus) = HandleRequestError(uri, ex, filePath);
                }
                catch (HttpRequestException ex)
                {
                    (result, dataRetrievalStatus) = HandleRequestError(uri, ex, filePath);
                }
                catch (TaskCanceledException ex)
                {
                    (result, dataRetrievalStatus) = HandleRequestError(uri, ex, filePath);
                }
                catch (WebException ex)
                {
                    (result, dataRetrievalStatus) = HandleRequestError(uri, ex, filePath);
                }
            }

            return (result, dataRetrievalStatus);
        }

        internal async Task<string> GetPageWithRetryAsync(
            HttpClient client,
            Uri uri,
            int maxRetries,
            int initialDelayMilliseconds)
        {
            for (int retry = 0; ; retry++)
            {
                int delayMilliseconds = initialDelayMilliseconds * (1 << retry);
                bool retryRequestException = true;
                try
                {
                    using (var response = await client.GetAsync(uri))
                    {
                        if (response.IsSuccessStatusCode)
                        {
                            return await response.Content.ReadAsStringAsync();
                        }

                        int statusCode = (int)response.StatusCode;
                        bool transientStatus = statusCode == 408 || statusCode == 429 ||
                            statusCode == 500 || statusCode == 502 || statusCode == 503 || statusCode == 504;
                        if (!transientStatus || retry == maxRetries)
                        {
                            retryRequestException = false;
                            response.EnsureSuccessStatusCode();
                        }

                        Logger.Log.InfoFormat("Request to {0} returned HTTP {1}; retrying in {2} ms (retry {3} of {4})",
                            uri, statusCode, delayMilliseconds, retry + 1, maxRetries);
                    }
                }
                catch (HttpRequestException ex) when (retryRequestException && retry < maxRetries)
                {
                    Logger.Log.InfoFormat("Request to {0} failed: {1}; retrying in {2} ms (retry {3} of {4})",
                        uri, ex.Message, delayMilliseconds, retry + 1, maxRetries);
                }
                catch (TaskCanceledException ex) when (retry < maxRetries)
                {
                    Logger.Log.InfoFormat("Request to {0} timed out: {1}; retrying in {2} ms (retry {3} of {4})",
                        uri, ex.Message, delayMilliseconds, retry + 1, maxRetries);
                }
                catch (WebException ex) when (retry < maxRetries)
                {
                    Logger.Log.InfoFormat("Request to {0} failed: {1}; retrying in {2} ms (retry {3} of {4})",
                        uri, ex.Message, delayMilliseconds, retry + 1, maxRetries);
                }

                await _delayAsync(delayMilliseconds);
            }
        }

        private static string GetNextPage(IEnumerable<ILinkObject> links)
        {
            foreach (var link in links)
            {
                if (link.Rel == "next")
                {
                    return LinkToString(link);
                }
            }
            return null;
        }

        private static HalJsonParseResult AggregatePagedResults(List<HalJsonParseResult> pages)
        {
            if (pages.Count == 1)
            {
                return pages[0];
            }

            var firstPage = pages[0];
            var embeddedResources = new List<IEmbeddedResourceObject>();
            foreach (var page in pages)
            {
                if (page.EmbeddedResources != null)
                {
                    foreach (var embeddedResource in page.EmbeddedResources)
                    {
                        embeddedResources.Add(embeddedResource);
                    }
                }
            }

            return new HalJsonParseResult(firstPage.Links, embeddedResources, firstPage.StateValues);
        }

        private static int GetTotalItems(HalJsonParseResult result)
        {
            int totalItems = 0;
            foreach (IStateValue stateValue in result.StateValues)
            {
                if (stateValue.Name == "total_items")
                {
                    totalItems = Int32.Parse(stateValue.Value);
                }
            }
            return totalItems;
        }

        private static JObject ConvertResultToJson(HalJsonParseResult result)
        {
            var json = new JObject();
            var embeddedResources = new JArray();
            foreach (var resourceObject in result.EmbeddedResources)
            {
                embeddedResources.Add(ConvertEmbeddedResourceToJson(resourceObject));
            }

            json["_embedded"] = new JObject
            {
                ["_entries"] = embeddedResources
            };
            json["_links"] = ConvertLinksToJson(result.Links);
            foreach (var state in result.StateValues)
            {
                var value = ConvertStateValueToJson(state);
                if (value != null)
                {
                    json[state.Name] = value;
                }
            }

            return json;
        }

        private static JObject ConvertEmbeddedResourceToJson(IEmbeddedResourceObject resourceObject)
        {
            var resourceJson = new JObject();
            foreach (var state in resourceObject.State.Values)
            {
                var value = ConvertStateValueToJson(state);
                if (value != null)
                {
                    resourceJson[state.Name] = value;
                }
            }

            if (resourceObject.Embedded != null && resourceObject.Embedded.Count > 0)
            {
                var embedded = new JObject();
                foreach (var relation in resourceObject.Embedded)
                {
                    var resources = new JArray();
                    foreach (var embeddedResource in relation.Value)
                    {
                        resources.Add(ConvertEmbeddedResourceToJson(embeddedResource));
                    }
                    embedded[relation.Key] = resources;
                }
                resourceJson["_embedded"] = embedded;
            }

            if (resourceObject.Links != null && resourceObject.Links.Count > 0)
            {
                resourceJson["_links"] = ConvertLinksToJson(resourceObject.Links.Values.SelectMany(links => links));
            }

            return resourceJson;
        }

        private static JObject ConvertLinksToJson(IEnumerable<ILinkObject> links)
        {
            var linksJson = new JObject();
            foreach (var relation in links.GroupBy(link => link.Rel))
            {
                var relationLinks = new JArray();
                foreach (var link in relation)
                {
                    relationLinks.Add(new JObject { ["href"] = link.Href.ToString() });
                }
                linksJson[relation.Key] = relationLinks;
            }
            return linksJson;
        }

        private static JToken ConvertStateValueToJson(IStateValue state)
        {
            JToken value;
            switch (state.Type)
            {
                case "Object":
                case "Array":
                case "Integer":
                case "Float":
                    value = JToken.Parse(state.Value);
                    break;
                case "Boolean":
                    value = new JValue(bool.Parse(state.Value));
                    break;
                case "Null":
                    return null;
                default:
                    value = new JValue(state.Value);
                    break;
            }

            return RemoveEmptyValues(value);
        }

        private static JToken RemoveEmptyValues(JToken value)
        {
            if (value is JObject jsonObject)
            {
                foreach (var property in jsonObject.Properties().ToList())
                {
                    var cleanedValue = RemoveEmptyValues(property.Value);
                    if (cleanedValue == null)
                    {
                        property.Remove();
                    }
                    else
                    {
                        property.Value = cleanedValue;
                    }
                }

                return jsonObject.Count == 0 ? null : jsonObject;
            }

            if (value is JArray jsonArray)
            {
                for (int i = jsonArray.Count - 1; i >= 0; i--)
                {
                    var cleanedValue = RemoveEmptyValues(jsonArray[i]);
                    if (cleanedValue == null)
                    {
                        jsonArray.RemoveAt(i);
                    }
                    else
                    {
                        jsonArray[i] = cleanedValue;
                    }
                }

                return jsonArray.Count == 0 ? null : jsonArray;
            }

            return value.Type == JTokenType.Null ? null : value;
        }

        private static (HalJsonParseResult, int) HandleRequestError(Uri uri, Exception ex, string filePath)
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

        private static HalJsonParseResult GetDataFromFile(string filePath)
        {
            using (StreamReader reader = new StreamReader(filePath))
            {
                var resourceJson = reader.ReadToEnd();
                var halJsonParser = new HalJsonParser();
                return halJsonParser.Parse(resourceJson);
            }
        }

        private static void WriteDataToFile(string filePath, object dataObject)
        {
            using (StreamWriter file = File.CreateText(filePath))
            {
                JsonSerializer serializer = new JsonSerializer();
                serializer.Serialize(file, dataObject);
            }
        }
    }
}
