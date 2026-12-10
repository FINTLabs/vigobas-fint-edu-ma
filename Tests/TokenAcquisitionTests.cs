using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using VigoBAS.FINT.Edu;

namespace VigoBAS.FINT.Edu.Tests
{
    [TestClass]
    public class TokenAcquisitionTests
    {
        [AssemblyInitialize]
        public static void InitializeAssembly(TestContext _)
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveFromPackagesFolder;
        }

        [TestMethod]
        public void GetBearenToken_CallsTokenEndpoint_WhenTokenEndpointReturnsSuccessPayload()
        {
            using (var endpoint = new SingleRequestTokenEndpoint(
                HttpStatusCode.OK,
                "{\"access_token\":\"token-123\",\"token_type\":\"Bearer\",\"expires_in\":3600,\"scope\":\"scope-a scope-b\"}"))
            {
                var extension = new EzmaExtension();
                var token = InvokeGetBearenToken(
                    extension,
                    endpoint.TokenAddress,
                    "client-id",
                    "client-secret",
                    "username",
                    "password",
                    "scope-a scope-b");

                Assert.AreEqual(1, endpoint.RequestCount);
                Assert.IsNull(token);
            }
        }

        [TestMethod]
        public void GetBearenToken_ReturnsNull_WhenTokenEndpointReturnsOauthError()
        {
            using (var endpoint = new SingleRequestTokenEndpoint(
                HttpStatusCode.BadRequest,
                "{\"error\":\"invalid_grant\",\"error_description\":\"Invalid credentials\"}"))
            {
                var extension = new EzmaExtension();
                var token = InvokeGetBearenToken(
                    extension,
                    endpoint.TokenAddress,
                    "client-id",
                    "client-secret",
                    "username",
                    "wrong-password",
                    "scope-a scope-b");

                Assert.AreEqual(1, endpoint.RequestCount);
                Assert.IsNull(token);
            }
        }

        private static string InvokeGetBearenToken(
            EzmaExtension extension,
            string accessTokenUri,
            string clientId,
            string clientSecret,
            string username,
            string password,
            string scope)
        {
            var getBearerToken = typeof(EzmaExtension).GetMethod("GetBearenToken", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(getBearerToken);

            return (string)getBearerToken.Invoke(extension, new object[]
            {
                accessTokenUri,
                clientId,
                clientSecret,
                username,
                password,
                scope
            });
        }

        private static Assembly ResolveFromPackagesFolder(object sender, ResolveEventArgs args)
        {
            var requestedName = new AssemblyName(args.Name).Name;
            var packageRelativePaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["System.Text.Json"] = "packages\\System.Text.Json.11.0.1\\lib\\net462\\System.Text.Json.dll",
                ["System.Text.Encodings.Web"] = "packages\\System.Text.Encodings.Web.11.0.1\\lib\\net462\\System.Text.Encodings.Web.dll",
                ["Microsoft.Bcl.AsyncInterfaces"] = "packages\\Microsoft.Bcl.AsyncInterfaces.11.0.1\\lib\\net462\\Microsoft.Bcl.AsyncInterfaces.dll",
                ["System.Memory"] = "packages\\System.Memory.4.6.3\\lib\\net462\\System.Memory.dll",
                ["System.Buffers"] = "packages\\System.Buffers.4.6.1\\lib\\net462\\System.Buffers.dll",
                ["System.Runtime.CompilerServices.Unsafe"] = "packages\\System.Runtime.CompilerServices.Unsafe.6.1.2\\lib\\net462\\System.Runtime.CompilerServices.Unsafe.dll"
            };

            if (!packageRelativePaths.TryGetValue(requestedName, out var relativePath))
            {
                return null;
            }

            var repositoryRoot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", ".."));
            var assemblyPath = Path.Combine(repositoryRoot, relativePath);

            return File.Exists(assemblyPath) ? Assembly.LoadFrom(assemblyPath) : null;
        }

        private sealed class SingleRequestTokenEndpoint : IDisposable
        {
            private readonly HttpListener _listener;
            private readonly Task _serveRequestTask;

            public SingleRequestTokenEndpoint(HttpStatusCode statusCode, string jsonBody)
            {
                var reservedPortListener = new TcpListener(IPAddress.Loopback, 0);
                reservedPortListener.Start();
                var localEndPoint = (IPEndPoint)reservedPortListener.LocalEndpoint;
                var prefix = $"http://127.0.0.1:{localEndPoint.Port}/";
                reservedPortListener.Stop();

                TokenAddress = $"{prefix}connect/token";

                _listener = new HttpListener();
                _listener.Prefixes.Add(prefix);
                _listener.Start();

                _serveRequestTask = Task.Run(() => ServeSingleRequestAsync(statusCode, jsonBody));
            }

            public string TokenAddress { get; }

            public int RequestCount { get; private set; }

            public void Dispose()
            {
                _listener.Stop();
                try
                {
                    _serveRequestTask.GetAwaiter().GetResult();
                }
                catch (Exception ex) when (ex is HttpListenerException || ex is ObjectDisposedException || ex is SocketException)
                {
                }
                finally
                {
                    _listener.Close();
                }
            }

            private async Task ServeSingleRequestAsync(HttpStatusCode statusCode, string jsonBody)
            {
                try
                {
                    var context = await _listener.GetContextAsync().ConfigureAwait(false);
                    RequestCount++;

                    context.Response.StatusCode = (int)statusCode;
                    context.Response.ContentType = "application/json";

                    var bodyBytes = Encoding.UTF8.GetBytes(jsonBody);
                    context.Response.ContentLength64 = bodyBytes.Length;

                    using (var output = context.Response.OutputStream)
                    {
                        await output.WriteAsync(bodyBytes, 0, bodyBytes.Length).ConfigureAwait(false);
                        await output.FlushAsync().ConfigureAwait(false);
                    }
                }
                catch (Exception ex) when (ex is HttpListenerException || ex is ObjectDisposedException || ex is SocketException)
                {
                }
            }
        }
    }
}