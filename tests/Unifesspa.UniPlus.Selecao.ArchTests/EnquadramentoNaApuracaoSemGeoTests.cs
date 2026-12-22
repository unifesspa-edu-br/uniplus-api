namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// A apuração do enquadramento e a leitura das entradas da classificação leem a residência gravada no envio e nunca consultam o serviço de endereços: a resposta da
/// inscrição enviada não se recalcula depois do envio (ADR-0181).
/// </summary>
public sealed class EnquadramentoNaApuracaoSemGeoTests
{
    private static readonly string[] Apuracao =
    [
        "Unifesspa.UniPlus.Selecao.Application.Services.ApuracaoDoEnquadramento",
        "Unifesspa.UniPlus.Selecao.Application.Services.ResolucaoDosDadosDasInscricoes",
        "Unifesspa.UniPlus.Selecao.Application.Services.DadosCitadosNaVersaoFixada",
        "Unifesspa.UniPlus.Selecao.Application.Services.LeituraDasEntradasDaClassificacao",
    ];

    [Fact(DisplayName = "A apuração do enquadramento e a leitura da classificação não dependem da conferência de endereço no serviço de endereços")]
    public void ApuracaoDoEnquadramento_NaoDependeDaConferenciaDeEndereco()
    {
        Types().That().HaveFullName(Apuracao[0]).Or().HaveFullName(Apuracao[1]).Or().HaveFullName(Apuracao[2]).Or().HaveFullName(Apuracao[3]).GetObjects(ArquiteturaDaSelecao.Produto)
            .Should().HaveCount(4, "as quatro classes que leem as respostas da inscrição enviada precisam existir para a regra valer");

        IArchRule regra = Types().That().HaveFullName(Apuracao[0]).Or().HaveFullName(Apuracao[1]).Or().HaveFullName(Apuracao[2]).Or().HaveFullName(Apuracao[3])
            .Should().NotDependOnAnyTypesThat().HaveFullName(typeof(IConferenciaEnderecoGeo).FullName!)
            .Because("a residência da inscrição enviada vem do que foi gravado no envio");

        regra.Check(ArquiteturaDaSelecao.Produto);
    }
}
