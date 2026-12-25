namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

public sealed class VotacaoNaListaDeCadastrosTests
{
    [Fact]
    public async Task Listar_VotacaoAberta_InformaQuantosFaltamESeQuemConsultaVotou()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.Listar(caso.Cadastro);
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();

        VotacaoNaListaDto daIntegrante = await DaListaAsync(caso);
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Vice);
        VotacaoNaListaDto daVice = await DaListaAsync(caso);

        (daIntegrante.Situacao.Codigo, daIntegrante.Faltam, daIntegrante.EuVotei).Should().Be(("ABERTA", 1, true));
        (daVice.Faltam, daVice.EuVotei).Should().Be((1, false));
    }

    [Fact]
    public async Task Buscar_VotacaoAberta_InformaOMesmoResumoDaLista()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.AcharPeloNumero(caso.Cadastro);
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();

        VotacaoNaListaDto daBusca = (await caso.Cenario.BuscarAsync(new("7000"))).Value!.Itens.Single().Votacao!;

        (daBusca.Situacao.Codigo, daBusca.Faltam, daBusca.EuVotei).Should().Be(("ABERTA", 1, true));
    }

    // A lista só conta os votos: não lê o conteúdo de nenhum.
    [Fact]
    public async Task Listar_NaoLeOConteudoDosVotos()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.Listar(caso.Cadastro);

        await DaListaAsync(caso);

        await caso.Cenario.Votacoes.DidNotReceiveWithAnyArgs().ObterAsync(default, default);
    }

    [Fact]
    public async Task Listar_BancaDeAtoIndividual_NaoInformaVotacao()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(BancaQueAvaliaCadastrosDeTeste.Criar());
        caso.Cenario.Listar(caso.Cadastro);

        (await caso.Cenario.ListarAsync()).Value!.Itens.Single().Votacao.Should().BeNull();

        await caso.Cenario.Votacoes.DidNotReceiveWithAnyArgs().ListarParaContarAsync(default!, default);
    }

    private static async Task<VotacaoNaListaDto> DaListaAsync(CenarioDeVotacaoDeTeste caso) =>
        (await caso.Cenario.ListarAsync()).Value!.Itens.Single().Votacao!;
}
