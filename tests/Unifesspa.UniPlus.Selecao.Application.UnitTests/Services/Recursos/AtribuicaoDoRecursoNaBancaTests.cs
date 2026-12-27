namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AtribuicaoDoRecursoNaBancaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Assumir_ReservadoAQuemAvaliou_OutraPessoaNaoAssume(bool redesignar)
    {
        CenarioDaBancaQueJulga cenario = Criar("QUEM_AVALIOU", redesignar);
        Parecer(cenario, cenario.Vice.Id);
        cenario.Atua(cenario.Integrante);
        (await cenario.ConsultarAsync()).ValorEsperado().Atribuicao!.PodeAssumir.Should().BeFalse();
        (await AssumirAsync(cenario)).IsFailure.Should().BeTrue();
        cenario.Atua(cenario.Vice);
        (await cenario.ConsultarAsync()).ValorEsperado().Atribuicao!.PodeAssumir.Should().BeTrue();
        (await AssumirAsync(cenario)).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atribuir_ReservadoAOutraPessoa_RespeitaDeclaracao(bool redesignar)
    {
        CenarioDaBancaQueJulga cenario = Criar("QUEM_AVALIOU", redesignar);
        Parecer(cenario, cenario.Vice.Id);
        (await cenario.ListarPessoasAsync()).ValorEsperado().Any(p => p.DesignacaoId == cenario.Integrante.Id).Should().Be(redesignar);
        (await AtribuirAsync(cenario, cenario.Integrante.Id)).IsSuccess.Should().Be(redesignar);
    }

    [Fact]
    public async Task Atribuir_ReservaSemDeclaracaoDeRedesignacao_PermiteComJustificativa()
    {
        CenarioDaBancaQueJulga cenario = Criar("QUEM_AVALIOU", null);
        Parecer(cenario, cenario.Vice.Id);
        (await AtribuirAsync(cenario, cenario.Integrante.Id)).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atribuir_JaAtribuido_RespeitaDeclaracao(bool redesignar)
    {
        CenarioDaBancaQueJulga cenario = Criar("SEM_PREFERENCIA", redesignar);
        AtribuicaoDoJulgamento atribuicao = cenario.Entregar(cenario.Vice);
        (await cenario.ListarPessoasAsync()).ValorEsperado().Any(p => p.DesignacaoId == cenario.Integrante.Id).Should().Be(redesignar);
        Result<ReciboDaAtribuicaoDoRecursoDto> resultado = await AtribuirRecursoDoJulgamentoCommandHandler.Handle(
            new(cenario.Alvo(null), cenario.Integrante.Id, atribuicao.Id, CenarioDaBancaQueJulga.Justificativa),
            cenario.SobTrava(), new ConferenciaDoDestino(cenario.Designacoes, cenario.Inscricoes), cenario.Cifrador, cenario.Gravacao(), CancellationToken.None);
        resultado.IsSuccess.Should().Be(redesignar);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atribuir_RecursoLivre_PermiteMesmoSemRedesignacao(bool redesignar)
    {
        CenarioDaBancaQueJulga cenario = Criar("SEM_PREFERENCIA", redesignar);
        (await cenario.ListarPessoasAsync()).ValorEsperado().Should().Contain(p => p.DesignacaoId == cenario.Integrante.Id);
        (await AtribuirAsync(cenario, cenario.Integrante.Id)).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atribuir_QuemAvaliouSaiuSemSubstituicao_RespeitaDeclaracao(bool redesignar)
    {
        CenarioDaBancaQueJulga cenario = Criar("QUEM_AVALIOU", redesignar);
        Parecer(cenario, cenario.Vice.Id);
        cenario.Vice.Revogar(cenario.Integrante.Pessoa, cenario.Relogio.GetUtcNow()).IsSuccess.Should().BeTrue();
        (await cenario.ListarPessoasAsync()).ValorEsperado().Any(p => p.DesignacaoId == cenario.Integrante.Id).Should().Be(redesignar);
        (await AtribuirAsync(cenario, cenario.Integrante.Id)).IsSuccess.Should().Be(redesignar);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Assumir_ChamadaSemCriterio_ReservaAQuemAvaliou(bool redesignar)
    {
        CenarioDaBancaQueJulga cenario = Criar(null, redesignar);
        Parecer(cenario, cenario.Vice.Id);
        cenario.Atua(cenario.Integrante);
        (await AssumirAsync(cenario)).IsFailure.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Assumir_QuemAvaliouSubstituido_ReservaAQuemSubstitui(bool redesignar)
    {
        CenarioDaBancaQueJulga cenario = Criar("QUEM_AVALIOU", redesignar);
        DesignacaoNaBanca substituta = cenario.Banca.Suplente("substituta");
        cenario.Banca.Substituir(cenario.Integrante, substituta, 1, 5);
        Parecer(cenario, cenario.Integrante.Id);
        cenario.Atua(substituta);
        (await AssumirAsync(cenario)).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atribuir_SomenteOutroAvaliador_QuemAvaliouNaoRecebe(bool redesignar)
    {
        CenarioDaBancaQueJulga cenario = Criar("SOMENTE_OUTRO_AVALIADOR", redesignar);
        cenario.Avaliacoes.ListarQuemAvaliouAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => pedido.Arg<IReadOnlyCollection<Guid>>().Select(id => (id, cenario.Vice.Pessoa))
                .ToLookup(par => par.id, par => par.Pessoa));
        (await cenario.ListarPessoasAsync()).ValorEsperado().Should().NotContain(p => p.DesignacaoId == cenario.Vice.Id);
        (await AtribuirAsync(cenario, cenario.Vice.Id)).IsFailure.Should().BeTrue();
        (await AtribuirAsync(cenario, cenario.Integrante.Id)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Montar_SemCriterioForaDaChamada_NaoConsultaAvaliacoes()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        await cenario.Montagem.MontarAsync(cenario.Julgamento, CenarioDaBancaQueJulga.BancaId,
            cenario.Relogio.GetUtcNow(), CancellationToken.None);
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarDasInscricoesAsync(default!, default!, default);
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarQuemAvaliouAsync(default!, default);
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ObterUltimoRegistradoAsync(default!, default);
    }

    [Fact]
    public async Task Montar_CriterioQuemAvaliou_NaoConsultaListaDeAvaliadores()
    {
        CenarioDaBancaQueJulga cenario = Criar("QUEM_AVALIOU", false);
        Parecer(cenario, cenario.Vice.Id);
        await cenario.Montagem.MontarAsync(cenario.Julgamento, CenarioDaBancaQueJulga.BancaId,
            cenario.Relogio.GetUtcNow(), CancellationToken.None);
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarQuemAvaliouAsync(default!, default);
    }

    private static CenarioDaBancaQueJulga Criar(string? criterio, bool? redesignar)
    {
        HabilitacaoComRecursoDeTeste habilitacao = new();
        RegraDeDeliberacao regra = RegraDeDeliberacao.Criar(new(ModoDeDeliberacao.AtoIndividual.Codigo(), 3, 0,
            new(null, null, null, null, null), TemVicePresidente: true)).ValorEsperado();
        ConfiguracaoPublicada configuracao = habilitacao.Publicar(idDaBanca: CenarioDaBancaQueJulga.BancaId, regra: regra);
        DeclararAtribuicao(configuracao, criterio, redesignar);
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(habilitacao.Documental),
            TipoMotivoDeDecisao.AnaliseDocumental, null, Guid.NewGuid());
        CenarioDaBancaQueJulga cenario = new(leituraDoEdital: Leitura(configuracao), contestada: contestada);
        cenario.Ato = cenario.Ato with { UmaSoPessoaDecide = true };
        PrepararAvaliacao(cenario, configuracao, habilitacao.Documental);
        return cenario;
    }

    private static void DeclararAtribuicao(ConfiguracaoPublicada configuracao, string? criterio, bool? redesignar)
    {
        BancaRequerida banca = configuracao.Cronograma.CronogramaFases.SelectMany(fase => fase.BancasRequeridas)
            .Single(banca => banca.Id == CenarioDaBancaQueJulga.BancaId);
        banca.DeclararDistribuicaoDosCadastros(null, "ESCOLHA_DO_AVALIADOR", "banca", criterio).IsSuccess.Should().BeTrue();
        banca.DeclararRedesignacao(null, redesignar);
    }

    private static IRegistroCodecsEnvelope Leitura(ConfiguracaoPublicada configuracao)
    {
        IRegistroCodecsEnvelope leitura = Substitute.For<IRegistroCodecsEnvelope>();
        leitura.LeAVersao(Arg.Any<string>()).Returns(true);
        leitura.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(pedido =>
        {
            EnvelopeReidratado lido = new EnvelopeCodec().Reidratar(pedido.Arg<VersaoConfiguracao>()).ValorEsperado();
            return Result<EnvelopeReidratado>.Success(new(configuracao, lido.Dados, lido.HashDocumento, lido.FusoHorario,
                lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo));
        });
        return leitura;
    }

    private static void Parecer(CenarioDaBancaQueJulga cenario, Guid designacaoId)
    {
        cenario.Avaliacoes.ObterUltimoRegistradoAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new UltimoParecer(Guid.NewGuid(), Guid.NewGuid(), designacaoId, CenarioDaBancaQueJulga.BancaId, BancaDeTeste.Dia(1)));
    }

    private static void PrepararAvaliacao(CenarioDaBancaQueJulga cenario, ConfiguracaoPublicada configuracao, Guid etapaId)
    {
        Guid banca = configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == etapaId).Bancas.Single().Id;
        cenario.Avaliacoes.ListarDasInscricoesAsync(Arg.Any<ChamadaAvaliada>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new AvaliacaoNaAnalise(Guid.NewGuid(), banca, Guid.NewGuid(), null, cenario.Julgamento.InscricaoId)]);
    }

    private static Task<Result<ReciboDaAssuncaoDoRecursoDto>> AssumirAsync(CenarioDaBancaQueJulga cenario) =>
        AssumirRecursoDoJulgamentoCommandHandler.Handle(new(cenario.Alvo(null)), cenario.SobTrava(), cenario.Gravacao(), CancellationToken.None);

    private static Task<Result<ReciboDaAtribuicaoDoRecursoDto>> AtribuirAsync(CenarioDaBancaQueJulga cenario, Guid destino) =>
        AtribuirRecursoDoJulgamentoCommandHandler.Handle(new(cenario.Alvo(null), destino, null, CenarioDaBancaQueJulga.Justificativa),
            cenario.SobTrava(), new ConferenciaDoDestino(cenario.Designacoes, cenario.Inscricoes), cenario.Cifrador, cenario.Gravacao(), CancellationToken.None);
}
