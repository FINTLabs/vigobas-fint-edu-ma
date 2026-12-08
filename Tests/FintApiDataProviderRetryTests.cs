using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using VigoBAS.FINT.Edu;

namespace VigoBAS.FINT.Edu.Tests
{
    [TestClass]
    public class FintApiDataProviderRetryTests
    {
        private static readonly Uri RequestUri = new Uri("https://example.test/resources");

        [DataTestMethod]
        [DataRow(408)]
        [DataRow(429)]
        [DataRow(500)]
        [DataRow(502)]
        [DataRow(503)]
        [DataRow(504)]
        public async Task GetPageWithRetryAsync_RetriesTransientStatus_ThenReturnsSuccess(int statusCode)
        {
            var handler = new SequenceHandler(
                () => new HttpResponseMessage((HttpStatusCode)statusCode),
                () => SuccessResponse("response body"));
            var delays = new List<int>();
            var provider = CreateProvider(delays);

            using (var client = new HttpClient(handler))
            {
                var body = await provider.GetPageWithRetryAsync(client, RequestUri, 5, 1000);

                Assert.AreEqual("response body", body);
                Assert.AreEqual(2, handler.RequestCount);
                CollectionAssert.AreEqual(new[] { 1000 }, delays);
            }
        }

        [DataTestMethod]
        [DataRow(400)]
        [DataRow(401)]
        [DataRow(404)]
        public async Task GetPageWithRetryAsync_DoesNotRetryPermanentStatus(int statusCode)
        {
            var handler = new SequenceHandler(
                () => new HttpResponseMessage((HttpStatusCode)statusCode));
            var delays = new List<int>();
            var provider = CreateProvider(delays);

            using (var client = new HttpClient(handler))
            {
                await Assert.ThrowsExceptionAsync<HttpRequestException>(
                    () => provider.GetPageWithRetryAsync(client, RequestUri, 5, 1000));

                Assert.AreEqual(1, handler.RequestCount);
                Assert.AreEqual(0, delays.Count);
            }
        }

        [DataTestMethod]
        [DataRow("http")]
        [DataRow("timeout")]
        [DataRow("web")]
        public async Task GetPageWithRetryAsync_RetriesRequestException_ThenReturnsSuccess(string exceptionType)
        {
            var handler = new SequenceHandler(
                () => throw CreateRetryableException(exceptionType),
                () => SuccessResponse("response body"));
            var delays = new List<int>();
            var provider = CreateProvider(delays);

            using (var client = new HttpClient(handler))
            {
                var body = await provider.GetPageWithRetryAsync(client, RequestUri, 5, 1000);

                Assert.AreEqual("response body", body);
                Assert.AreEqual(2, handler.RequestCount);
                CollectionAssert.AreEqual(new[] { 1000 }, delays);
            }
        }

        [TestMethod]
        public async Task GetPageWithRetryAsync_StopsAfterFiveRetries()
        {
            var handler = new SequenceHandler(
                () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
                () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
                () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
                () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
                () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
                () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            var delays = new List<int>();
            var provider = CreateProvider(delays);

            using (var client = new HttpClient(handler))
            {
                await Assert.ThrowsExceptionAsync<HttpRequestException>(
                    () => provider.GetPageWithRetryAsync(client, RequestUri, 5, 1000));

                Assert.AreEqual(6, handler.RequestCount);
                CollectionAssert.AreEqual(new[] { 1000, 2000, 4000, 8000, 16000 }, delays);
            }
        }

        [DataTestMethod]
        [DataRow("http")]
        [DataRow("timeout")]
        [DataRow("web")]
        public async Task GetPageWithRetryAsync_StopsRetryingExceptionsAfterFiveRetries(string exceptionType)
        {
            var handler = new SequenceHandler(
                () => throw CreateRetryableException(exceptionType),
                () => throw CreateRetryableException(exceptionType),
                () => throw CreateRetryableException(exceptionType),
                () => throw CreateRetryableException(exceptionType),
                () => throw CreateRetryableException(exceptionType),
                () => throw CreateRetryableException(exceptionType));
            var delays = new List<int>();
            var provider = CreateProvider(delays);

            using (var client = new HttpClient(handler))
            {
                Exception thrownException = null;
                try
                {
                    await provider.GetPageWithRetryAsync(client, RequestUri, 5, 1000);
                }
                catch (Exception ex)
                {
                    thrownException = ex;
                }

                Assert.IsNotNull(thrownException);
                Assert.AreEqual(CreateRetryableException(exceptionType).GetType(), thrownException.GetType());
                Assert.AreEqual(6, handler.RequestCount);
                CollectionAssert.AreEqual(new[] { 1000, 2000, 4000, 8000, 16000 }, delays);
            }
        }

        private static FintApiDataProvider CreateProvider(ICollection<int> delays)
        {
            return new FintApiDataProvider(
                string.Empty,
                delayMilliseconds =>
                {
                    delays.Add(delayMilliseconds);
                    return Task.CompletedTask;
                });
        }

        private static HttpResponseMessage SuccessResponse(string body)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body)
            };
        }

        private static Exception CreateRetryableException(string exceptionType)
        {
            switch (exceptionType)
            {
                case "http":
                    return new HttpRequestException("transient request failure");
                case "timeout":
                    return new TaskCanceledException("request timed out");
                case "web":
                    return new WebException("transient web failure");
                default:
                    throw new ArgumentOutOfRangeException(nameof(exceptionType));
            }
        }

        private sealed class SequenceHandler : HttpMessageHandler
        {
            private readonly Queue<Func<HttpResponseMessage>> _responses;

            public SequenceHandler(params Func<HttpResponseMessage>[] responses)
            {
                _responses = new Queue<Func<HttpResponseMessage>>(responses);
            }

            public int RequestCount { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                try
                {
                    return Task.FromResult(_responses.Dequeue()());
                }
                catch (Exception ex)
                {
                    return Task.FromException<HttpResponseMessage>(ex);
                }
            }
        }
    }
}
