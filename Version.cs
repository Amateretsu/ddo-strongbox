// SPDX-License-Identifier: MPL-2.0
using System.Reflection;
[assembly: AssemblyProduct("Vault")]
#if CONVERTER
[assembly: AssemblyTitle("Vault Catalog Converter")]
#else
[assembly: AssemblyTitle("Vault Inventory")]
#endif
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.22")]
[assembly: AssemblyInformationalVersion(Release.Version)]
static class Release { public const string Version="0.1.0-beta.22"; }
