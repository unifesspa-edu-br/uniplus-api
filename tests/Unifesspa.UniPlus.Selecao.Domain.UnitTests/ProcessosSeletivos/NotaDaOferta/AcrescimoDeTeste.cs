namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.NotaDaOferta;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class AcrescimoDeTeste
{
    internal static ConfiguracaoDoFada Com(decimal fator, decimal? teto = null, string versao = "v1") =>
        ConfiguracaoDoFada.Criar(
            ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), versao, new string('a', 64)), fator, teto, "SOLICITA_FATOR_ATENUACAO",
            new BaseLegalCongelada(Guid.CreateVersion7(), "RESOLUCAO_DE_TESTE", "RESOLUCAO", "Resolução de teste", "Inclusão regional", [("1504208", "Marabá", "PA")])).Value!;
}
