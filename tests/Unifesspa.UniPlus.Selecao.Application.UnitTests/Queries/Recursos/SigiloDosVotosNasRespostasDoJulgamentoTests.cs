namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Nenhuma resposta do julgamento de recurso diz quem deu cada voto, do registro da proposta até a decisão.</summary>
public sealed class SigiloDosVotosNasRespostasDoJulgamentoTests
{
    private readonly CenarioDaBancaQueJulga _cenario = new(tipo: TipoMotivoDeDecisao.AnaliseDocumental);
    private readonly List<string> _respostas = [];

    [Fact(DisplayName = "Do registro da proposta até a decisão, nenhuma resposta identifica quem votou")]
    public async Task FluxoInteiro_NaoIdentificaQuemVotou()
    {
        await VotarEDevolverAsync();
        await VotarEDecidirAsync();

        string[] identificacoes =
        [
            "Pessoa de Teste", "emissor", "\"presidencia\"", "\"vice\"", "\"integrante\"",
            _cenario.Presidencia.Id.ToString(), _cenario.Vice.Id.ToString(), _cenario.Integrante.Id.ToString(),
        ];
        _respostas.Should().NotBeEmpty();
        foreach (string identificacao in identificacoes)
        {
            _respostas.Should().NotContain(resposta => resposta.Contains(identificacao, StringComparison.Ordinal), $"'{identificacao}' identifica quem votou");
        }
    }

    [Fact(DisplayName = "Com a votação aberta, quem não votou recebe a mesma resposta quando os outros dois trocam os votos entre si")]
    public async Task VotosTrocados_MesmaResposta()
    {
        await _cenario.RegistrarPropostaAsync();
        await _cenario.VotarAsync(_cenario.Integrante, "FAVORAVEL");
        await _cenario.VotarAsync(_cenario.Presidencia, "DESFAVORAVEL");
        _cenario.Atua(_cenario.Vice);
        string antes = JsonSerializer.Serialize((await _cenario.ConsultarAsync()).ValorEsperado());

        await _cenario.VotarAsync(_cenario.Integrante, "DESFAVORAVEL");
        await _cenario.VotarAsync(_cenario.Presidencia, "FAVORAVEL");
        _cenario.Atua(_cenario.Vice);

        JsonSerializer.Serialize((await _cenario.ConsultarAsync()).ValorEsperado()).Should().Be(antes);
    }

    [Theory(DisplayName = "Com um voto dado, trocar a função de quem votou não muda o que quem não votou recebe, conduzindo ou não")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FuncaoDeQuemVotouTrocada_MesmaResposta(bool conduz)
    {
        string comOVotoDaIntegrante = await VistoPeloViceAsync(conduz, static cenario => cenario.Integrante);
        string comOVotoDaPresidencia = await VistoPeloViceAsync(conduz, static cenario => cenario.Presidencia);

        comOVotoDaPresidencia.Should().Be(comOVotoDaIntegrante);
    }

    [Fact(DisplayName = "Com a votação aberta, votos divididos e votos no mesmo sentido dão a mesma consulta")]
    public async Task VotosDivididos_MesmaResposta()
    {
        await _cenario.RegistrarPropostaAsync();
        await _cenario.VotarAsync(_cenario.Integrante, "FAVORAVEL");
        await _cenario.VotarAsync(_cenario.Presidencia, "DESFAVORAVEL");
        _cenario.Atua(_cenario.Vice);
        string divididos = JsonSerializer.Serialize((await _cenario.ConsultarAsync()).ValorEsperado());

        await _cenario.VotarAsync(_cenario.Presidencia, "FAVORAVEL");
        _cenario.Atua(_cenario.Vice);

        JsonSerializer.Serialize((await _cenario.ConsultarAsync()).ValorEsperado()).Should().Be(divididos);
    }

    // O que depende dos votos; cada cenário tem os próprios identificadores, que ficam fora.
    private static async Task<string> VistoPeloViceAsync(bool conduz, Func<CenarioDaBancaQueJulga, DesignacaoNaBanca> quemVota)
    {
        CenarioDaBancaQueJulga cenario = new();
        cenario.Propor();
        await cenario.VotarAsync(quemVota(cenario), "FAVORAVEL").ConfigureAwait(false);
        cenario.Atua(cenario.Vice);
        if (!conduz) { cenario.Negar(PermissaoSelecao.RecursosPresidirJulgamento); }
        JulgamentoDeRecursoParaABancaDto consulta = (await cenario.ConsultarAsync().ConfigureAwait(false)).ValorEsperado();
        return JsonSerializer.Serialize(new { consulta.Votacao, consulta.MinhaParticipacao });
    }

    private async Task VotarEDevolverAsync()
    {
        _cenario.Atua(_cenario.Presidencia);
        Guardar((await _cenario.RegistrarPropostaAsync()).ValorEsperado());
        await VotarGuardandoAsync("DESFAVORAVEL");
        await ConsultarComoCadaUmAsync();
        _cenario.Atua(_cenario.Presidencia);
        Guardar((await _cenario.DevolverAsync()).ValorEsperado());
        await ConsultarComoCadaUmAsync();
    }

    private async Task VotarEDecidirAsync()
    {
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        _cenario.Escolher(motivo);
        Guardar((await _cenario.RegistrarPropostaAsync()).ValorEsperado());
        await VotarGuardandoAsync("DESFAVORAVEL");
        _cenario.Atua(_cenario.Presidencia);
        Guardar((await _cenario.EncerrarAsync()).ValorEsperado());
        await ConsultarComoCadaUmAsync();
        _cenario.Atua(_cenario.Presidencia);
        Guardar((await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).ValorEsperado());
        await ConsultarComoCadaUmAsync();
        await ListarAsync();
    }

    private async Task VotarGuardandoAsync(string sentidoDaPresidencia)
    {
        _cenario.Atua(_cenario.Integrante);
        Guardar((await _cenario.VotarAsync("FAVORAVEL")).ValorEsperado());
        _cenario.Atua(_cenario.Presidencia);
        Guardar((await _cenario.VotarAsync(sentidoDaPresidencia)).ValorEsperado());
    }

    private async Task ConsultarComoCadaUmAsync()
    {
        foreach (DesignacaoNaBanca quem in new[] { _cenario.Integrante, _cenario.Vice, _cenario.Presidencia })
        {
            _cenario.Atua(quem);
            Guardar((await _cenario.ConsultarAsync()).ValorEsperado());
        }
    }

    private async Task ListarAsync()
    {
        _cenario.Julgamentos.ListarDaBancaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<FiltroDaListaDeJulgamentos>(),
            Arg.Any<PaginaPedida>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaDeJulgamentos([_cenario.Julgamento], null, null, null, _cenario.Relogio.GetUtcNow()));
        ListarJulgamentosDeRecursoDaBancaQuery consulta = new(_cenario.Julgamento.ProcessoSeletivoId, _cenario.Ato,
            Situacao: null, new(null, null, 10, PaginationDirection.Next, IncluirTotal: false));

        Guardar((await ListarJulgamentosDeRecursoDaBancaQueryHandler.Handle(consulta, _cenario.Julgamentos, _cenario.Montagem,
            _cenario.AcessoAoJulgamento, _cenario.Relogio, _cenario.Protegidos, CancellationToken.None)).ValorEsperado());
    }

    private void Guardar<T>(T resposta) => _respostas.Add(JsonSerializer.Serialize(resposta));
}
