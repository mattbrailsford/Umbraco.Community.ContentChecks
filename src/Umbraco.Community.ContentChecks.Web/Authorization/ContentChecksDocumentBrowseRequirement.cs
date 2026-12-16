using Microsoft.AspNetCore.Authorization;

namespace Umbraco.Community.ContentChecks.Web.Authorization;

/// <summary>
/// Satisfied when the current backoffice user has Browse permission on the document whose key is
/// the request's <c>contentKey</c> route value. Admins pass, as they do for the CMS's own check.
/// </summary>
internal sealed class ContentChecksDocumentBrowseRequirement : IAuthorizationRequirement;
