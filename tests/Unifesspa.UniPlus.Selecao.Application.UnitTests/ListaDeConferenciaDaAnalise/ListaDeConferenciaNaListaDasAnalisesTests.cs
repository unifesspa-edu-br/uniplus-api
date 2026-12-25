namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ListaDeConferenciaDaAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas.CenarioDoCadastroDasBancas;

/// <summary>O que a lista das análises com bancas mostra da lista de conferência.</summary>
public sealed class ListaDeConferenciaNaListaDasAnalisesTests
{
    [Fact(DisplayName = "Sem escolha e sem lista no edital, a análise vem sem lista, com o aviso e a revisão zero")]
    public async Task Listar_SemLista_Avisa()
    {
        CenarioDoCadastroDasBancas cenario = new();

        AnaliseComBancasDto analise = await AnaliseAsync(cenario, cenario.Documental);

        (analise.ListaDeConferencia, analise.EtagDaListaDeConferencia, analise.AvisoDaListaDeConferencia)
            .Should().Be((null, "\"0\"", "Análise sem lista de conferência"));
    }

    [Fact(DisplayName = "Sem escolha, vem a lista que o edital declara para todas as bancas da análise, sem aviso e com a revisão zero")]
    public async Task Listar_SoComALista_DoEdital()
    {
        CenarioDoCadastroDasBancas cenario = new(bancasAMais: static bancas => bancas
            .ComItensDeConferencia("documental", "Do edital")
            .ComItensDeConferencia("documental_2", "Do edital"));

        AnaliseComBancasDto analise = await AnaliseAsync(cenario, cenario.Documental);

        ListaDeConferenciaDaAnaliseDto lista = analise.ListaDeConferencia!;
        (lista.Origem.Codigo, lista.ListaId, lista.Nome, lista.EscolhidaEm).Should().Be(("DECLARADA_NO_EDITAL", null, null, null));
        lista.Itens.Should().Equal(new ItemDaListaDaAnaliseDto("item_1", "Do edital"));
        (analise.EtagDaListaDeConferencia, analise.AvisoDaListaDeConferencia).Should().Be(("\"0\"", null));
    }

    [Theory(DisplayName = "Sem escolha e com listas diferentes no edital, a análise vem sem lista, com o aviso das listas diferentes")]
    [InlineData("Um texto", "Outro texto")]
    [InlineData("Um texto", null)]
    [InlineData(null, "Outro texto")]
    public async Task Listar_ListasDiferentes_Avisa(string? daPrimeira, string? daSegunda)
    {
        CenarioDoCadastroDasBancas cenario = new(bancasAMais: bancas => bancas
            .ComItensDeConferencia("documental", daPrimeira is null ? [] : [daPrimeira])
            .ComItensDeConferencia("documental_2", daSegunda is null ? [] : [daSegunda]));

        AnaliseComBancasDto analise = await AnaliseAsync(cenario, cenario.Documental);

        (analise.ListaDeConferencia, analise.EtagDaListaDeConferencia).Should().Be((null, "\"0\""));
        analise.AvisoDaListaDeConferencia.Should().StartWith("As bancas desta análise não têm a mesma lista de conferência no edital.");
    }

    [Fact(DisplayName = "A lista escolhida vale no lugar da do edital e traz os itens copiados, quem escolheu e a revisão nova")]
    public async Task Listar_ComEscolha_TrazACopia()
    {
        CenarioDoCadastroDasBancas cenario = new(bancasAMais: static bancas => bancas.ComItensDeConferencia("hetero", "Do edital"));
        Guid lista = cenario.ListaNoCadastro("Aparência", itens: new Configuracao.Contracts.ItemDaListaDeConferenciaView("aparencia", "Aparência", false));
        (await cenario.EscolherLista(cenario.Hetero, lista, Lida("\"0\""), cenario.Etapa)).IsSuccess.Should().BeTrue();

        AnaliseComBancasDto analise = await AnaliseAsync(cenario, cenario.Hetero);

        ListaDeConferenciaDaAnaliseDto lida = analise.ListaDeConferencia!;
        (lida.Origem.Codigo, lida.ListaId, lida.Codigo, lida.Nome, lida.EscolhidaEm, lida.EscolhidaPorNome)
            .Should().Be(("ESCOLHIDA_PELA_UNIDADE", lista, "APARÊNCIA", "Aparência", CenarioDaFormaDeEncaminhamento.Agora, "Rebeca de Teste"));
        lida.Itens.Should().Equal(new ItemDaListaDaAnaliseDto("aparencia", "Aparência"));
        (analise.EtagDaListaDeConferencia, analise.AvisoDaListaDeConferencia).Should().Be(("\"1\"", null));
    }

    [Fact(DisplayName = "Na análise de recurso sem lista não há aviso, porque a escolha é opcional")]
    public async Task Listar_Recurso_NaoAvisa()
    {
        CenarioDoCadastroDasBancas cenario = new(
            bancasAMais: static bancas => bancas.ComBancaNaFase("recurso", TipoDeBanca.AnaliseDeRecursos, ["LI_PPI"]));

        AnaliseComBancasDto analise = await AnaliseAsync(cenario, cenario.DaFase("recurso"));

        (analise.ListaDeConferencia, analise.AvisoDaListaDeConferencia).Should().Be((null, null));
    }

    [Fact(DisplayName = "Na análise de recurso com listas diferentes no edital, o aviso das listas diferentes sai")]
    public async Task Listar_RecursoComListasDiferentes_Avisa()
    {
        CenarioDoCadastroDasBancas cenario = new(bancasAMais: static bancas => bancas
            .ComBancaNaFase("recurso", TipoDeBanca.AnaliseDeRecursos, ["LI_PPI"])
            .ComBancaNaFase("recurso_2", TipoDeBanca.AnaliseDeRecursos, ["LI_PPI"])
            .ComItensDeConferencia("recurso", "Do edital"));

        AnaliseComBancasDto analise = await AnaliseAsync(cenario, cenario.DaFase("recurso"));

        analise.AvisoDaListaDeConferencia.Should().StartWith("As bancas desta análise não têm a mesma lista de conferência no edital.");
    }

    private static async Task<AnaliseComBancasDto> AnaliseAsync(CenarioDoCadastroDasBancas cenario, Guid primeiraBanca) =>
        (await cenario.Processo.Listar()).Value!.Analises.Single(analise => analise.BancaDeclaradaId == primeiraBanca);
}
