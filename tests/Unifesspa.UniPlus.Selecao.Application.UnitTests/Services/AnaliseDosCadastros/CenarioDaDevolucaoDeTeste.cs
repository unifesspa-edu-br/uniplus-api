namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// O cadastro do cenário do parecer, devolvido por quem conduz a banca, com o pedido em dia com ele. Nasce sem parecer;
/// <see cref="ComParecerAsync"/> registra um antes.
/// </summary>
internal sealed class CenarioDaDevolucaoDeTeste
{
    internal const uint VersaoDepois = 8;
    internal const string Justificativa = "O documento precisa de outra conferência.";

    private readonly IComprovanteDaInscricaoRepository _comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();
    private readonly IVotacoesDaAvaliacaoRepository _votacoes = Substitute.For<IVotacoesDaAvaliacaoRepository>();

    internal CenarioDaDevolucaoDeTeste()
    {
        _usuario.Issuer.Returns("emissor-de-teste");
        _usuario.UserId.Returns("presidencia");
        _relogio.GetUtcNow().Returns(CenarioDoParecerDeTeste.Instante);
        ReceberEnvios(1);
        _comprovantes.ContarComprovantesDasConvocacoesAsync(Parecer.Encaminhamento.InscricaoId, Arg.Any<CancellationToken>()).Returns([]);
        Parecer.Cifrador.CifrarAsync(Arg.Any<ConteudoDaDevolucao>(), Arg.Any<CancellationToken>())
            .Returns(TextoSensivelCifrado.Reidratar([9]));
        // No ato individual não há votação.
        _votacoes.ListarParaContarAsync(default!, default).ReturnsForAnyArgs(chamada => chamada.Arg<IReadOnlyCollection<Guid>>()
            .ToDictionary(static id => id, static id => new VotacoesDaAvaliacao(id, [], [], [])));
    }

    internal CenarioDoParecerDeTeste Parecer { get; } = new();

    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();

    internal string ETagDepois => RevisaoDoCadastro.ETagDe(VersaoDepois, Parecer.ComprovantesLidos, Parecer.EscolhaDaListaId);

    internal static async Task<CenarioDaDevolucaoDeTeste> ComParecerAsync()
    {
        CenarioDaDevolucaoDeTeste cenario = new();
        CenarioDoParecerDeTeste parecer = cenario.Parecer;
        await parecer.GravarAsync((await parecer.PrepararAsync()).Value!);
        parecer.Unidade.ClearReceivedCalls();
        // A primeira leitura da versão é a da conferência; a segunda, a da versão que a gravação deixou.
        parecer.Avaliacoes.ObterVersaoDaLinha(parecer.Avaliacao).Returns(CenarioDoParecerDeTeste.VersaoDaLinha, VersaoDepois);
        return cenario;
    }

    internal void ReceberEnvios(int quantos) => _comprovantes
        .ObterEmissoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
        .Returns([.. Enumerable.Repeat(new EmissaoDoComprovante(Parecer.Encaminhamento.InscricaoId, CenarioDoParecerDeTeste.Instante), quantos)]);

    internal DevolverCadastroCommand Comando(string? etag = null, string? justificativa = Justificativa) => new(
        Parecer.Pedido().ProcessoSeletivoId, Parecer.Ato, Parecer.Avaliacao.Id, PrecondicaoIfMatch.DeTags([etag ?? Parecer.ETag]),
        justificativa);

    internal Task<Result<DevolucaoPreparada>> PrepararAsync(string? justificativa = Justificativa) =>
        new PreparoDaDevolucao(Parecer.Cifrador).PrepararAsync(justificativa, CancellationToken.None);

    /// <summary>Devolve o cadastro lido com um envio na inscrição.</summary>
    internal async Task<Result<CadastroDevolvidoDto>> DevolverAsync(DevolverCadastroCommand? comando = null)
    {
        DevolverCadastroCommand pedido = comando ?? Comando();
        CadastroLidoParaADevolucao lido = new(Parecer.Encaminhamento,
            new(Parecer.Itens, Parecer.ComprovantesLidos, Parecer.EscolhaDaListaId, EnviouNestaConvocacao: true),
            new(Parecer.Encaminhamento.InscricaoId, 1));
        return await Devolucao().DevolverAsync(pedido, lido, await PrepararAsync(pedido.Justificativa), CancellationToken.None);
    }

    private DevolucaoDoCadastro Devolucao() => new(
        new TravasDoCadastro(Parecer.Processos, Composicoes, Parecer.Designacoes, Parecer.Avaliacoes),
        new ConferenciaDaDevolucao(Parecer.Verificador, Parecer.SituacaoDaBanca(), new(Parecer.Inscricoes), Parecer.Avaliacoes, _votacoes,
            Parecer.Cadastros),
        new GravacaoDaDevolucao(Parecer.Avaliacoes, Parecer.Unidade),
        new EnviosDaInscricao(_comprovantes), new AutoriaDoAto(_usuario, _relogio));
}
