namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Results;

public interface IProjecaoDaVersaoPublicada
{
    Result<JsonObject> Projetar(VersaoPublicada versao);
}
