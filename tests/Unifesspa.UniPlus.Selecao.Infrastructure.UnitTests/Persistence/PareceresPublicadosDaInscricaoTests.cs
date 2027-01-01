namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

public sealed class PareceresPublicadosDaInscricaoTests
{
    private readonly IAvaliacoesDaConvocacaoRepository _avaliacoes = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    private readonly ICifradorDoParecer _cifrador = Substitute.For<ICifradorDoParecer>();
    private readonly Guid _atoId = Guid.NewGuid();
    private readonly Guid _inscricaoId = Guid.NewGuid();

    [Fact]
    public async Task ListarAsync_SemResultados_DevolveListaVazia()
    {
        IReadOnlyList<ParecerPublicadoDaInscricao> lidos = await Leitor().ListarAsync(
            [], CancellationToken.None);

        lidos.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_ParecerPublicadoAusente_FalhaSemDecifrar()
    {
        ResultadoPublicadoDaAvaliacao linha = new(_atoId, _inscricaoId, OrigemDoResultadoDaAvaliacao.Parecer,
            new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
        Func<Task> ler = async () => await Leitor().ListarAsync([linha], CancellationToken.None);
        await ler.Should().ThrowAsync<InvalidOperationException>();
        await _cifrador.DidNotReceiveWithAnyArgs().DecifrarDecisoesAsync(default!, default);
    }

    [Fact]
    public async Task ListarAsync_SemEnvio_DevolveOrigemSemBancaNemMotivos()
    {
        ResultadoPublicadoDaAvaliacao linha = new(_atoId, _inscricaoId, OrigemDoResultadoDaAvaliacao.SemEnvio, null);
        IReadOnlyList<ParecerPublicadoDaInscricao> lidos = await Leitor().ListarAsync([linha], CancellationToken.None);
        lidos.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new ParecerPublicadoDaInscricao(null, false, [], OrigemDoResultadoDaAvaliacao.SemEnvio));
    }

    [Fact]
    public async Task ListarAsync_DoisPareceres_DecifraEmConjuntoEPreservaOrdem()
    {
        ParecerDaBanca primeiro = Parecer();
        ParecerDaBanca segundo = Parecer();
        Guid motivo = Guid.NewGuid();
        _avaliacoes.ListarPareceresAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([primeiro, segundo]);
        _cifrador.DecifrarDecisoesAsync(Arg.Any<IReadOnlyList<ParecerDaBanca>>(), Arg.Any<CancellationToken>()).Returns([
            new(new(primeiro.Id, true, motivo, null), []), new(new(segundo.Id, false, motivo, null), [])]);
        IReadOnlyList<ParecerPublicadoDaInscricao> lidos = await Leitor().ListarAsync([Linha(segundo), Linha(primeiro)], CancellationToken.None);
        lidos.Select(static p => p.Deferida).Should().Equal(false, true);
        await _cifrador.Received(1).DecifrarDecisoesAsync(Arg.Is<IReadOnlyList<ParecerDaBanca>>(p => p.Count == 2), CancellationToken.None);
    }

    private ResultadoPublicadoDaAvaliacao Linha(ParecerDaBanca parecer) => new(_atoId, _inscricaoId,
        OrigemDoResultadoDaAvaliacao.Parecer, new(parecer.AvaliacaoId, Guid.NewGuid(), parecer.Id));

    private static ParecerDaBanca Parecer()
    {
        DateTimeOffset instante = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(EncaminhamentoDaConvocacao.Criar(
            new(Guid.NewGuid(), NumeroDaChamada.Criar(1).Value!, Guid.NewGuid(), Guid.NewGuid()),
            new(Guid.NewGuid(), Guid.NewGuid(), "AC"), Guid.NewGuid(), Guid.NewGuid(), instante));
        VotacaoDaAvaliacao votacao = VotacaoDaAvaliacao.Criar(avaliacao.Id, 1,
            new(new ApuracaoDaVotacao(SentidoDoMotivo.Favoravel, 3, 0), FormaDoResultado.Unanimidade), [], null, instante);
        DesignacaoNaBanca presidencia = DesignacaoNaBanca.Criar(Guid.NewGuid(), new PessoaDaBanca("emissor", "conta"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia, instante);
        Guid id = Guid.NewGuid();
        ParecerFinalPreparado preparado = new(new(new(id, true, Guid.NewGuid(), null), [], new(id, null, [])),
            new(id, ConteudoCifradoDoParecer.Reidratar([1]), [], ConteudoCifradoDasMarcacoes.Reidratar([2])));
        return avaliacao.ConcluirPelaVotacao(votacao, presidencia, preparado, [Guid.NewGuid()], null, instante);
    }

    private PareceresPublicadosDaInscricao Leitor() => new(_avaliacoes, _cifrador, Substitute.For<IAgendaDasBancasRepository>());
}
