using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Controllers;

using Microsoft.AspNetCore.Mvc;

using Swashbuckle.AspNetCore.Annotations;

namespace G4.Recorders.Uia.Controllers
{
    [Route("/api/v4/g4/recorders/uia/recorder")]
    [SwaggerTag(description: Catalog.Tag)]
    public class RecorderContractController(
        IRecorderRepository<object> repository,
        IRecorderRecordingRepository recordings,
        IRecorderInputRepository input) : RecorderContractControllerBase(repository, recordings, input)
    {
        #region *** Nested Types ***
        // Holds the published wording of this controller's tag. The actions and their wording are inherited from
        // the shared base, so this class only places them under the UIA recorder's route prefix. The text is a
        // published wire contract: clients read it in the recorder's OpenAPI document.
        private static class Catalog
        {
            public const string Tag = "The routes every recorder family serves the same way: the capabilities " +
                "report, screenshot-point conversion, and the recording lifecycle.";
        }
        #endregion
    }
}
