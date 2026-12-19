namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Conformidade;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class ItensDasPartesRecusadasTests
{
    private static readonly (string Ponteiro, string Dimensao)[] Casos =
    [
        ("/divulgacao/x", DimensaoConformidade.Divulgacao),
        ("/cadastroDeReserva/x", DimensaoConformidade.CadastroDeReserva),
        ("/manifestacaoDeInteresse/x", DimensaoConformidade.ManifestacaoDeInteresse),
        ("/importacao/x", DimensaoConformidade.ImportacaoDoResultado),
        ("/taxaDeInscricao/x", DimensaoConformidade.TaxaInscricao),
        ("/preenchimentoDasVagas/x", DimensaoConformidade.PreenchimentoDasVagas),
        ("/atendimento/x", DimensaoConformidade.AtendimentoEspecializado),
        ("/fada/x", DimensaoConformidade.Fada),
        ("/provaPresencial/x", DimensaoConformidade.ProvaPresencial),
        ("/opcoesDeCurso/0", DimensaoConformidade.DistribuicaoVagas),
        ("/formularios/0", DimensaoConformidade.ColetaDeDados),
        ("/motivosDeDecisao/0", DimensaoConformidade.Cronograma),
        ("/classificacao/x", DimensaoConformidade.Classificacao),
        ("/cronograma/fases/0", DimensaoConformidade.Cronograma),
        ("/etapas/0", DimensaoConformidade.Etapas),
        ("/documentosExigidos/0", DimensaoConformidade.ExigenciasDocumentais),
        ("/identificacao/nome", DimensaoConformidade.Identificacao),
        ("/identificacao/localidadeCodigoIbge", DimensaoConformidade.ContagemDePrazos),
        ("/identificacao/algoritmoContagemPrazo", DimensaoConformidade.ContagemDePrazos),
    ];

    public static IEnumerable<object[]> BlocosEDimensoes => Casos.Select(static caso => new object[] { caso.Ponteiro, caso.Dimensao });

    [Theory(DisplayName = "A parte recusada vira item pendente com o código da causa e do ponteiro, a mensagem da causa e a dimensão do bloco")]
    [MemberData(nameof(BlocosEDimensoes))]
    public void ParteRecusada_ViraItemPendente(string ponteiro, string dimensao)
    {
        IReadOnlyList<ItemConformidade> itens = ItensDasPartesRecusadas.Itens(ComPartes(Causa(ponteiro, "A.Codigo", "mensagem da causa")));

        itens.Should().Equal(new ItemConformidade($"A.Codigo:{ponteiro}", dimensao, "mensagem da causa", Ok: false));
    }

    [Fact]
    public void Itens_OrdemDeRemanejamentoAntigaRecusada_RetornaDimensaoDoPreenchimento()
    {
        const string ponteiro = "/ordemDeRemanejamento";
        const string codigo = PreenchimentoDasVagasErrorCodes.OrdemDeRemanejamentoAntigaNaoAceita;
        IReadOnlyList<ItemConformidade> itens = ItensDasPartesRecusadas.Itens(ComPartes(Causa(ponteiro, codigo, "mensagem")));
        itens.Should().Equal(new ItemConformidade($"{codigo}:{ponteiro}", DimensaoConformidade.PreenchimentoDasVagas, "mensagem", Ok: false));
    }

    [Fact(DisplayName = "Os itens seguem a ordem das partes recusadas")]
    public void Itens_SeguemAOrdemDasPartes()
    {
        IReadOnlyList<ItemConformidade> itens = ItensDasPartesRecusadas.Itens(
            ComPartes(Causa("/etapas/1", "A.Um", "um"), Causa("/fada/x", "A.Dois", "dois")));

        itens.Select(static item => item.Codigo).Should().Equal("A.Um:/etapas/1", "A.Dois:/fada/x");
    }

    [Fact(DisplayName = "Sem parte recusada não há item")]
    public void OrigemVazia_NaoTemItem() =>
        ItensDasPartesRecusadas.Itens(ConfiguracaoDeclaradaDeTeste.Vazia()).Should().BeEmpty();

    [Fact(DisplayName = "Bloco desconhecido lança")]
    public void BlocoDesconhecido_Lanca()
    {
        Action itens = () => ItensDasPartesRecusadas.Itens(ComPartes(Causa("/inexistente/0", "A.Codigo", "m")));

        itens.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static FieldError Causa(string ponteiro, string codigo, string mensagem) => new(ponteiro, new DomainError(codigo, mensagem));

    private static ConfiguracaoDeclarada ComPartes(params FieldError[] causas) =>
        ConfiguracaoDeclaradaDeTeste.Vazia().ComOrigem(
            new OrigemNoDocumento(new Dictionary<string, IReadOnlyList<int>>(), [.. causas.Select(static (causa, posicao) => new ParteRecusada("lista", null, posicao, causa))]));
}
