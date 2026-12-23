namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.Syntax.Elements.Types;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// A apuração do enquadramento, a das etapas por que o convocado passa e a dos dados que a etapa analisa leem a residência gravada
/// no envio e nunca consultam o serviço de endereços: a resposta da inscrição enviada não se recalcula depois do envio (ADR-0181).
/// </summary>
public sealed class EnquadramentoNaApuracaoSemGeoTests
{
    private static readonly string[] Apuracao =
    [
        "Unifesspa.UniPlus.Selecao.Application.Services.ApuracaoDoEnquadramento",
        "Unifesspa.UniPlus.Selecao.Application.Services.EnquadramentoNaVersaoFixada",
        "Unifesspa.UniPlus.Selecao.Application.Services.ApuracaoPorVersaoDoFormulario",
        "Unifesspa.UniPlus.Selecao.Application.Services.DadosDasCondicoesNaVersaoFixada",
        "Unifesspa.UniPlus.Selecao.Application.Services.PublicoDosLugaresNaVersaoFixada",
        "Unifesspa.UniPlus.Selecao.Application.Services.PassagemDosConvocadosPelosLugares",
        "Unifesspa.UniPlus.Selecao.Application.Services.DadosAnalisadosNaVersaoFixada",
        "Unifesspa.UniPlus.Selecao.Application.Services.ApuracaoDosDadosAnalisados",
    ];

    [Fact(DisplayName = "A apuração do enquadramento não depende da conferência de endereço no serviço de endereços")]
    public void ApuracaoDoEnquadramento_NaoDependeDaConferenciaDeEndereco()
    {
        ClassesDaApuracao().GetObjects(ArquiteturaDaSelecao.Produto)
            .Should().HaveCount(Apuracao.Length, "todas as classes da apuração do enquadramento precisam existir para a regra valer");

        IArchRule regra = ClassesDaApuracao()
            .Should().NotDependOnAnyTypesThat().HaveFullName(typeof(IConferenciaEnderecoGeo).FullName!)
            .Because("a residência da inscrição enviada vem do que foi gravado no envio");

        regra.Check(ArquiteturaDaSelecao.Produto);
    }

    private static GivenTypesConjunction ClassesDaApuracao() => Types().That().HaveFullName(Apuracao[0]).Or().HaveFullName(Apuracao[1])
        .Or().HaveFullName(Apuracao[2]).Or().HaveFullName(Apuracao[3])
        .Or().HaveFullName(Apuracao[4]).Or().HaveFullName(Apuracao[5])
        .Or().HaveFullName(Apuracao[6]).Or().HaveFullName(Apuracao[7]);
}
