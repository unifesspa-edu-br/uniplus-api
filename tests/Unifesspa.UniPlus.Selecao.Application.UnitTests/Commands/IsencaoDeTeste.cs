namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O processo que passa a cobrar a taxa com fundamento de isenção, sem escolher nenhum motivo de decisão. Ele não ganha formulário de
/// isenção, então a conferência também recusa a taxa sem esse formulário.
/// </summary>
internal static class IsencaoDeTeste
{
    /// <summary>O processo em edição passa a cobrar a taxa com um fundamento de isenção e não escolhe motivo algum.</summary>
    public static void HabilitarSemMotivos(ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(processo);

        ConfiguracaoTaxaInscricao taxa = ConfiguracaoTaxaInscricao.Criar(true, 100m, ["CADASTRO_UNICO"]).Value!;
        processo.DefinirTaxaInscricao(taxa).IsSuccess.Should().BeTrue();
    }
}
