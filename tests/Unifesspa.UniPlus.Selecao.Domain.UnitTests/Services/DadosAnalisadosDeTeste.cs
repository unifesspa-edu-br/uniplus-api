namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os dados que a etapa analisa de quem não apresentou documento, e a procura de um deles.</summary>
internal static class DadosAnalisadosDeTeste
{
    internal static DadosAnalisados SemApresentarDocumento(this DadosQueAEtapaAnalisa daEtapa, AvaliacaoFormulario formulario) =>
        daEtapa.ApurarComDocumentos(formulario, EntradaDaAvaliacaoDaInscricao.SemApresentacoes, new HashSet<Guid>()).Value!.Dados;

    /// <summary>Se o dado é analisado no membro do grupo com a ocorrência informada.</summary>
    internal static bool Inclui(this DadosAnalisados analisados, string dado, string grupo, string ocorrenciaId) =>
        analisados.PorOcorrencia.TryGetValue((grupo, ocorrenciaId), out IReadOnlySet<string>? doMembro) && doMembro.Contains(dado);
}
