namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDasInscricoesDaDecisaoTests
{
    [Theory]
    [InlineData(InscricaoErrorCodes.NaoEncontrada)]
    [InlineData(InscricaoErrorCodes.NaoEnviada)]
    [InlineData(HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida)]
    [InlineData(HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida)]
    public async Task ConferirAsync_FalhaDaApuracao_ReapontaEUniformiza(string codigo)
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        c.Falhar(new FieldError("inscricaoIds[1]", new DomainError(codigo, "detalhe")));
        InscricoesAptas resultado = await c.ConferirAsync();
        resultado.Recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel),
            ("inscricaoIds[2]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel));
        resultado.Recusas.Select(r => r.Error.Message).Distinct().Should().ContainSingle();
        await c.Apuracao.Received(1).ApurarAsync(c.Condicoes.Homologacao!.Ocorrencia, c.Condicoes.Versao!.NumeroDaVersao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { c.Ids[0], c.Ids[2] })), CenarioDosProdutosPrevistos.Agora, CancellationToken.None);
    }

    [Fact]
    public async Task ConferirAsync_SugestaoDesfavoravel_RecusaNaPosicaoOriginal()
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        c.Propostas(new(c.Ids[0], SugestaoDaHomologacao.Deferir, [], null), new(c.Ids[2], SugestaoDaHomologacao.NaoDeferir, [], null));
        InscricoesAptas resultado = await c.ConferirAsync();
        resultado.Recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel),
            ("inscricaoIds[2]", ParecerDaInscricaoErrorCodes.DeferimentoSemSugestao));
    }

    [Fact]
    public async Task ConferirAsync_CondicaoEmApuracaoSemGrupoCumprido_RecusaDeferimento()
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        AvaliacaoDaCondicao pendente = new(null!, SituacaoDaCondicao.EmApuracao, null!);
        c.Propostas(new(c.Ids[0], SugestaoDaHomologacao.Deferir, [], null),
            new(c.Ids[2], SugestaoDaHomologacao.NaoDeferir, [[pendente]], null));
        InscricoesAptas resultado = await c.ConferirAsync();
        resultado.Recusas.Should().Contain(r => r.Field == "inscricaoIds[2]" && r.Error.Code == ParecerDaInscricaoErrorCodes.DeferimentoSemSugestao);
    }

    [Fact]
    public async Task ConferirAsync_FalhaGeralERepeticao_AcumulaNaOrdem()
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        c.Falhar(new FieldError(null, new DomainError("regra", "Falha da regra.")));
        c.Vigente(c.Ids[0], ResultadoDaDecisaoDaHomologacao.Deferida);
        InscricoesAptas resultado = await c.ConferirAsync();
        resultado.Recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel),
            (null, "regra"), ("inscricaoIds[0]", ParecerDaInscricaoErrorCodes.ParecerRepetido));
    }

    [Fact]
    public async Task ConferirAsync_Indeferimento_NaoApuraEIdentificaRepeticao()
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        c.Vigente(c.Ids[2], ResultadoDaDecisaoDaHomologacao.Indeferida);
        InscricoesAptas resultado = await c.ConferirAsync("INDEFERIDA");
        resultado.Recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel),
            ("inscricaoIds[2]", ParecerDaInscricaoErrorCodes.ParecerRepetido));
        await c.Apuracao.DidNotReceiveWithAnyArgs().ApurarAsync(default!, default, default, default, default);
    }

    [Fact]
    public async Task ConferirAsync_IndisponivelETextoRepetido_DecifraSomenteDisponivel()
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        TextoSensivelCifrado indisponivel = TextoSensivelCifrado.Reidratar([1]);
        TextoSensivelCifrado disponivel = TextoSensivelCifrado.Reidratar([2]);
        c.VigentesComTexto(indisponivel, disponivel);
        c.Cifrador.DecifrarAsync(disponivel, CancellationToken.None).Returns(TextoSensivel.Criar("Justificativa"));
        InscricoesAptas resultado = await c.ConferirAsync("INDEFERIDA", texto: "Justificativa");
        resultado.Recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel),
            ("inscricaoIds[2]", ParecerDaInscricaoErrorCodes.ParecerRepetido));
        await c.Cifrador.DidNotReceive().DecifrarAsync(indisponivel, Arg.Any<CancellationToken>());
        await c.Cifrador.Received(1).DecifrarAsync(disponivel, CancellationToken.None);
    }

    [Fact]
    public async Task ConferirAsync_IndisponivelSemSugestaoERepetido_OrdenaFamilias()
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        c.IndisponivelNaPrimeiraPosicao();
        c.Propostas(new(c.Ids[1], SugestaoDaHomologacao.NaoDeferir, [], null), new(c.Ids[2], SugestaoDaHomologacao.Deferir, [], null));
        c.Vigente(c.Ids[2], ResultadoDaDecisaoDaHomologacao.Deferida);
        InscricoesAptas resultado = await c.ConferirAsync();
        resultado.Recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("inscricaoIds[0]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel),
            ("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.DeferimentoSemSugestao),
            ("inscricaoIds[2]", ParecerDaInscricaoErrorCodes.ParecerRepetido));
    }

    [Fact]
    public async Task ConferirAsync_IndisponivelEFalhasDaApuracao_OrdenaEReapontaPosicoes()
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        c.IndisponivelNaPrimeiraPosicao();
        c.Falhar(new FieldError("inscricaoIds[1]", new DomainError("regra_b", "Falha.")),
            new FieldError("inscricaoIds[0]", new DomainError("regra_a", "Falha.")));
        InscricoesAptas resultado = await c.ConferirAsync();
        resultado.Recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("inscricaoIds[0]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel),
            ("inscricaoIds[1]", "regra_a"), ("inscricaoIds[2]", "regra_b"));
    }

    [Theory]
    [InlineData(null, false, null)]
    [InlineData("INDEFERIDA", true, null)]
    [InlineData("INDEFERIDA", false, " ")]
    public async Task ConferirAsync_DadosInvalidos_NaoCompara(string? resultado, bool semMotivo, string? texto)
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        c.Vigente(c.Ids[2], ResultadoDaDecisaoDaHomologacao.Indeferida);
        InscricoesAptas conferidas = await c.ConferirAsync(resultado, semMotivo ? Guid.Empty : c.Motivo, texto);
        conferidas.Recusas.Should().NotContain(r => r.Error.Code == ParecerDaInscricaoErrorCodes.ParecerRepetido);
    }

    [Fact]
    public async Task ConferirAsync_DadosCalculados_RetornaParaGravacao()
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        DadoCalculadoAGravar dado = new(c.Ids[0], 1, "DADO", JsonSerializer.SerializeToElement(1), new DateOnly(2026, 1, 1));
        c.ComCalculados(dado);
        (await c.ConferirAsync()).CalculadosAGravar.Should().ContainSingle().Which.Should().Be(dado);
    }

    [Fact]
    public async Task ConferirAsync_SemOcorrencia_ConfereApenasDisponibilidade()
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        c.Condicoes = c.Condicoes with { Homologacao = null };
        InscricoesAptas resultado = await c.ConferirAsync();
        resultado.Recusas.Should().ContainSingle(r => r.Field == "inscricaoIds[1]");
        await c.Apuracao.DidNotReceiveWithAnyArgs().ApurarAsync(default!, default, default, default, default);
    }

    [Fact]
    public async Task ConferirAsync_SemVersao_NaoConsultaInscricoes()
    {
        CenarioInscricoes c = await CenarioInscricoes.CriarAsync();
        c.Condicoes = c.Condicoes with { Versao = null };
        (await c.ConferirAsync()).Recusas.Should().BeEmpty();
        await c.Inscricoes.DidNotReceiveWithAnyArgs().ObterResumosAsync(default, default!, default!, default);
    }
}

internal sealed class CenarioInscricoes
{
    internal readonly IInscricaoRepository Inscricoes = Substitute.For<IInscricaoRepository>();
    internal readonly IApuracaoDaHomologacao Apuracao = Substitute.For<IApuracaoDaHomologacao>();
    internal readonly ICifradorDeTextoSensivel Cifrador = Substitute.For<ICifradorDeTextoSensivel>();
    private readonly IDecisoesDaHomologacaoRepository _decisoes = Substitute.For<IDecisoesDaHomologacaoRepository>();
    internal readonly Guid[] Ids = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
    internal readonly Guid Motivo = Guid.NewGuid();
    internal CondicoesDoAto Condicoes = null!;

    internal static async Task<CenarioInscricoes> CriarAsync()
    {
        CenarioDaConferenciaDoAto ato = new();
        await ato.PrepararAsync();
        CenarioInscricoes c = new() { Condicoes = (await ato.ConferirAsync(Guid.NewGuid())) with { FiltroDaBanca = FiltroDeModalidades.Ausente } };
        c.Inscricoes.ObterResumosAsync(ato.Apuracao.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), CancellationToken.None)
            .Returns([InscricoesDaApuracaoTests.Resumo(c.Ids[0]), InscricoesDaApuracaoTests.Resumo(c.Ids[2])]);
        c._decisoes.ObterVigentesAsync(Arg.Any<OcorrenciaDoItemDoEdital>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, DecisaoVigenteDaInscricao>());
        c.Propostas(new(c.Ids[0], SugestaoDaHomologacao.Deferir, [], null), new(c.Ids[2], SugestaoDaHomologacao.Deferir, [], null));
        return c;
    }

    internal void Falhar(params FieldError[] erros) => Apuracao.ApurarAsync(default!, default, default, default, default)
        .ReturnsForAnyArgs(Result<PropostasDaHomologacao>.ValidationFailure(erros));

    internal void IndisponivelNaPrimeiraPosicao() => Inscricoes.ObterResumosAsync(default, default!, default!, default)
        .ReturnsForAnyArgs([InscricoesDaApuracaoTests.Resumo(Ids[1]), InscricoesDaApuracaoTests.Resumo(Ids[2])]);

    internal void Propostas(params PropostaDaInscricao[] propostas) => Apuracao.ApurarAsync(default!, default, default, default, default)
        .ReturnsForAnyArgs(Result<PropostasDaHomologacao>.Success(new(Condicoes.Homologacao!.Ocorrencia, Condicoes.Versao!.NumeroDaVersao, propostas, [])));

    internal void ComCalculados(DadoCalculadoAGravar dado) => Apuracao.ApurarAsync(default!, default, default, default, default)
        .ReturnsForAnyArgs(Result<PropostasDaHomologacao>.Success(new(Condicoes.Homologacao!.Ocorrencia, Condicoes.Versao!.NumeroDaVersao,
            [new(Ids[0], SugestaoDaHomologacao.Deferir, [], null), new(Ids[2], SugestaoDaHomologacao.Deferir, [], null)], [dado])));

    internal void Vigente(Guid id, ResultadoDaDecisaoDaHomologacao resultado) => _decisoes.ObterVigentesAsync(default!, default!, default)
        .ReturnsForAnyArgs(new Dictionary<Guid, DecisaoVigenteDaInscricao> { [id] = new(Guid.NewGuid(), resultado, Motivo, null, default) });

    internal void VigentesComTexto(TextoSensivelCifrado indisponivel, TextoSensivelCifrado disponivel) =>
        _decisoes.ObterVigentesAsync(default!, default!, default).ReturnsForAnyArgs(new Dictionary<Guid, DecisaoVigenteDaInscricao>
        {
            [Ids[1]] = new(Guid.NewGuid(), ResultadoDaDecisaoDaHomologacao.Indeferida, Motivo, indisponivel, default),
            [Ids[2]] = new(Guid.NewGuid(), ResultadoDaDecisaoDaHomologacao.Indeferida, Motivo, disponivel, default),
        });

    internal Task<InscricoesAptas> ConferirAsync(string? resultado = "DEFERIDA", Guid? motivo = null, string? texto = null)
    {
        DisponibilidadeDasInscricoes disponibilidade = new(new InscricoesDaApuracao(Inscricoes), new(Substitute.For<IComprovanteDaInscricaoRepository>()));
        ConferenciaDasInscricoesDaDecisao servico = new(disponibilidade, Apuracao, _decisoes, new(Cifrador));
        return servico.ConferirAsync(PedidoDaDecisao.De(resultado, motivo ?? Motivo, Ids, texto), Condicoes, CenarioDosProdutosPrevistos.Agora, CancellationToken.None);
    }
}
