using Microsoft.AspNetCore.Authorization;

namespace Umbraco.Community.ContentChecks.Web.Authorization;

/// <summary>
/// Satisfied when the current backoffice user has Update permission on the document whose key is
/// the resource (start nodes included). Admins pass, as they do for the CMS's own check.
/// </summary>
internal sealed class ContentChecksDocumentUpdateRequirement : IAuthorizationRequirement;
