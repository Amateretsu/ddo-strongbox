// SPDX-License-Identifier: MPL-2.0
using System.Reflection;
[assembly: AssemblyProduct("DDO Strongbox")]
#if CONVERTER
[assembly: AssemblyTitle("DDO Strongbox Catalog Converter")]
#else
[assembly: AssemblyTitle("DDO Strongbox")]
#endif
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.39")]
[assembly: AssemblyInformationalVersion(Release.Version)]
static class Release { public const string Version="0.1.0-beta.39"; }
