namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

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

    // O filtro por situação escolhe os cadastros pelo mesmo cálculo que a consulta ao banco usa.
    [Fact]
    public async Task ListarEAbrir_VotosContadosSemParecerFinal_NaoApresentaOCadastroComoConcluido()
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().DecididaAsync();
        caso.Cenario.Listar(caso.Cadastro);

        CadastroDaBancaDto naLista = (await caso.Cenario.ListarAsync()).Value!.Itens.Single();
        CadastroAbertoDto aberto = (await caso.Cenario.AbrirAsync(caso.Cadastro.Avaliacao.Id)).Value!;

        (naLista.Situacao, naLista.Votacao!.Situacao.Codigo, aberto.Situacao).Should().Be(("EM_ANALISE", "AGUARDA_PARECER", "EM_ANALISE"));
        Enum.GetValues<SituacaoDoCadastroNaBanca>()
            .Where(situacao => AvaliacaoDaConvocacao.NaSituacaoDaVotacao(situacao).Compile()(caso.Cadastro.Avaliacao))
            .Should().Equal(SituacaoDoCadastroNaBanca.EmAnalise);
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
