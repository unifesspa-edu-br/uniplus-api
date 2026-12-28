namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDosRecursosSemBancaTests
{
    [Theory(DisplayName = "A rotina envia somente o recurso com escolha automática")]
    [InlineData(FormaDeEncaminhamento.Manual, false)]
    [InlineData(FormaDeEncaminhamento.Automatica, true)]
    public async Task Handle_ModoDaAnalise_EnviaSomenteSeEscolhida(FormaDeEncaminhamento modo, bool envia)
    {
        CenarioDoRecursoDeUmaChamada apoio = new();
        JulgamentoDeRecurso julgamento = Preparar(apoio, modo);
        IJulgamentosDeRecurso julgamentos = Repositorio([julgamento]);
        (PaginaDeRecursosConferida pagina, IEnumerable<object> mensagens) = await ConferirAsync(apoio, julgamentos, 2);
        pagina.UltimoJulgamentoId.Should().BeNull();
        mensagens.Should().HaveCount(envia ? 1 : 0);
        if (envia) { mensagens.Should().ContainSingle().Which.Should().Be(new EncaminharRecursoSemBanca(apoio.Processo, julgamento.Id)); }
    }

    [Fact(DisplayName = "A falha de um processo não impede o encaminhamento de outro")]
    public async Task Handle_FalhaEmUmProcesso_ContinuaOsDemais()
    {
        CenarioDoRecursoDeUmaChamada apoio = new();
        JulgamentoDeRecurso julgamento = Preparar(apoio, FormaDeEncaminhamento.Automatica);
        IJulgamentosDeRecurso julgamentos = Repositorio([julgamento]);
        Guid outro = Guid.NewGuid();
        julgamentos.ListarSemBancaAsync(null, 2, Arg.Any<CancellationToken>()).Returns([new(outro, Guid.NewGuid()), new(apoio.Processo, julgamento.Id)]);
        julgamentos.ListarParaEncaminharAsync(outro, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException());
        (_, IEnumerable<object> mensagens) = await ConferirAsync(apoio, julgamentos, 2);
        mensagens.Should().ContainSingle().Which.Should().Be(new EncaminharRecursoSemBanca(apoio.Processo, julgamento.Id));
    }

    [Fact(DisplayName = "Uma página cheia de recursos manuais continua a conferência")]
    public async Task Handle_PaginaCheiaDeManuais_ContinuaPeloUltimo()
    {
        CenarioDoRecursoDeUmaChamada apoio = new();
        JulgamentoDeRecurso primeiro = Preparar(apoio, FormaDeEncaminhamento.Manual);
        JulgamentoDeRecurso segundo = apoio.ComRecurso(primeiro.EtapaProcessoId!.Value, TipoMotivoDeDecisao.Heteroidentificacao);
        IJulgamentosDeRecurso julgamentos = Repositorio([primeiro, segundo]);
        (PaginaDeRecursosConferida pagina, IEnumerable<object> mensagens) = await ConferirAsync(apoio, julgamentos, 2);
        pagina.UltimoJulgamentoId.Should().Be(segundo.Id);
        mensagens.Should().BeEmpty();
    }

    private static JulgamentoDeRecurso Preparar(CenarioDoRecursoDeUmaChamada apoio, FormaDeEncaminhamento modo)
    {
        EditalComTodosOsRecursosDeTeste edital = new();
        apoio.Convocar(apoio.Chamada, edital.Publicar(apoio.Habilitacao));
        apoio.Cenario.Modo(new FormaEmVigor(modo, 1));
        Avaliar(apoio, edital.Hetero[0].Id);
        return apoio.ComRecurso(edital.Heteroidentificacao.Id, TipoMotivoDeDecisao.Heteroidentificacao);
    }

    private static void Avaliar(CenarioDoRecursoDeUmaChamada apoio, Guid banca)
    {
        Guid avaliacao = Guid.CreateVersion7();
        DesignacaoNaBanca pessoa = new BancaDeTeste(banca).Titular("pessoa_avaliadora", FuncaoNaBanca.Presidencia);
        apoio.Cenario.Avaliacoes.ListarDasInscricoesAsync(default!, default!, default).ReturnsForAnyArgs(
            [new AvaliacaoNaAnalise(Guid.CreateVersion7(), banca, avaliacao, null, apoio.Inscricao)]);
        apoio.Cenario.Avaliacoes.ListarQuemAvaliouAsync(default!, default).ReturnsForAnyArgs(
            new[] { (Id: avaliacao, Pessoa: pessoa.Pessoa) }.ToLookup(static item => item.Id, static item => item.Pessoa));
    }

    private static IJulgamentosDeRecurso Repositorio(JulgamentoDeRecurso[] lidos)
    {
        IJulgamentosDeRecurso julgamentos = Substitute.For<IJulgamentosDeRecurso>();
        julgamentos.TentarExclusividadeDosRecursosSemBancaAsync(Arg.Any<CancellationToken>()).Returns(true);
        julgamentos.ListarSemBancaAsync(null, 2, Arg.Any<CancellationToken>())
            .Returns(lidos.Select(static julgamento => new RecursoSemBanca(julgamento.ProcessoSeletivoId, julgamento.Id)).ToArray());
        julgamentos.ListarParaEncaminharAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(lidos);
        return julgamentos;
    }

    private static Task<(PaginaDeRecursosConferida Resposta, IEnumerable<object> Mensagens)> ConferirAsync(
        CenarioDoRecursoDeUmaChamada apoio, IJulgamentosDeRecurso julgamentos, int limite)
    {
        ConfiguracaoVigenteDoProcesso vigente = new(apoio.Cenario.Processos, apoio.Cenario.LeitorDaChamada);
        BancasDoRecursoDaChamada bancas = new(apoio.Cenario.Convocacoes, vigente);
        DistribuicaoDoRecursoDeChamada distribuicao = new(bancas, apoio.Cenario.Formas, apoio.Cenario.Aptidao);
        return ConferirRecursosSemBancaCommandHandler.Handle(new(null), julgamentos, distribuicao,
            Options.Create(new EncaminhamentoAsBancasOptions { TamanhoDaPagina = limite }), NullLogger.Instance, CancellationToken.None);
    }
}
