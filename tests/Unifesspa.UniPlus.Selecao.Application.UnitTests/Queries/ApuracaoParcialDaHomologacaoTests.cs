namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuracaoParcialDaHomologacaoTests
{
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();
    private readonly Guid _inscricao = Guid.Parse("00000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task Apurar_SemRecusa_RetornaMesmasPropostasDaApuracaoEstrita()
    {
        await PrepararAsync();
        Evidencias([EvidenciaDoRetornoDoInep.ComResultado(2024)]);
        Result<ApuracaoParcialDaHomologacao> parcial = await ApurarAsync();
        Result<PropostasDaHomologacao> estrita = await EstritaAsync();
        parcial.Value!.NaoApuradas.Should().BeEmpty();
        parcial.Value.Propostas.Should().BeEquivalentTo(estrita.Value);
    }

    [Fact]
    public async Task Apurar_EvidenciaDaInscricaoNaoLida_RetornaRecusaDaInscricao()
    {
        await PrepararAsync();
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[]);
        Result<ApuracaoParcialDaHomologacao> resultado = await ApurarAsync();
        resultado.Value!.NaoApuradas.Single().Causa.Code.Should().Be(HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida);
    }

    [Fact]
    public async Task Apurar_EvidenciaDaEdicaoNaoLida_RetornaRecusaDaInscricao()
    {
        await PrepararAsync();
        Evidencias([]);
        Result<ApuracaoParcialDaHomologacao> resultado = await ApurarAsync();
        resultado.Value!.NaoApuradas.Single().Causa.Code.Should().Be(HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida);
    }

    [Fact]
    public async Task Apurar_SemPeriodo_RetornaMesmaFalhaGeralDaApuracaoEstrita()
    {
        await _cenario.PrepararAsync(Regra(), [_cenario.Preliminar], true);
        Selecionar();
        Result<ApuracaoParcialDaHomologacao> parcial = await ApurarAsync();
        Result<PropostasDaHomologacao> estrita = await EstritaAsync();
        parcial.Error!.Code.Should().Be(estrita.Error!.Code);
    }

    [Fact]
    public async Task Apurar_EnquadramentoRecusado_RetornaOutraPropostaEMesmaCausaEstrita()
    {
        Guid segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");
        await PrepararEnquadramentoAsync(segunda);
        Result<ApuracaoParcialDaHomologacao> parcial = await ApurarDuasAsync(segunda);
        Result<PropostasDaHomologacao> estrita = await EstritaDuasAsync(segunda);
        parcial.Value!.Propostas.Propostas.Select(static item => item.InscricaoId).Should().Equal(segunda);
        parcial.Value.NaoApuradas.Single().Causa.Should().Be(estrita.Error);
    }

    [Fact]
    public async Task Apurar_EnquadramentoEEvidenciaRecusados_ConservaPrimeiraCausa()
    {
        Guid segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");
        await PrepararEnquadramentoAsync(segunda);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[new(segunda, [EvidenciaDoRetornoDoInep.ComResultado(2024)])]);
        Result<ApuracaoParcialDaHomologacao> parcial = await ApurarDuasAsync(segunda);
        Result<PropostasDaHomologacao> estrita = await EstritaDuasAsync(segunda);
        parcial.Value!.NaoApuradas.Single().Causa.Should().Be(estrita.Errors[0].Error);
        estrita.Errors[1].Error.Code.Should().Be(HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida);
    }

    [Fact]
    public async Task Apurar_ComEnquadramentoRecusado_RetornaCalculadosDosEnquadramentosBemSucedidos()
    {
        Guid segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");
        await PrepararEnquadramentoAsync(segunda, "FAIXA_ETARIA");
        _cenario.LeitorDasRespostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidasParaOEnquadramento>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(LidaComNascimento)]);
        Result<ApuracaoParcialDaHomologacao> resultado = await ApurarDuasAsync(segunda);
        resultado.Value!.NaoApuradas.Single().InscricaoId.Should().Be(_inscricao);
        resultado.Value.Propostas.CalculadosAGravar.Select(static item => item.InscricaoId).Should().Equal(segunda);
        resultado.Value.Propostas.CalculadosAGravar.Single().DadoCodigo.Should().Be("FAIXA_ETARIA");
        resultado.Value.Propostas.CalculadosAGravar.Single().Valor.GetInt32().Should().Be(26);
    }

    [Fact]
    public async Task Apurar_EvidenciaNaoLida_NaoRetornaCalculadosDaInscricao()
    {
        Guid segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");
        await PrepararEnquadramentoAsync(segunda, "FAIXA_ETARIA");
        _cenario.LeitorDasRespostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidasParaOEnquadramento>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(LidaComNascimento)]);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[]);
        Result<ApuracaoParcialDaHomologacao> resultado = await ApurarDuasAsync(segunda);
        resultado.Value!.Propostas.CalculadosAGravar.Should().BeEmpty();
        resultado.Value.NaoApuradas.Should().Contain(item => item.InscricaoId == segunda && item.Causa.Code == HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida);
    }

    [Fact]
    public async Task Apurar_EstritaBemSucedida_PreservaCalculados()
    {
        Guid segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");
        await PrepararEnquadramentoAsync(segunda, "FAIXA_ETARIA");
        _cenario.LeitorDasRespostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidasParaOEnquadramento>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(LidaComNascimento)]);
        _cenario.Inscricoes.ObterResumosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns([InscricoesDaApuracaoTests.Resumo(segunda) with { VersaoFormularioId = _cenario.VersaoId }]);
        Result<PropostasDaHomologacao> resultado = await _cenario.Servico().ApurarAsync(
            _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [segunda], CenarioDosProdutosPrevistos.Agora);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.CalculadosAGravar.Single().InscricaoId.Should().Be(segunda);
        resultado.Value.CalculadosAGravar.Single().Valor.GetInt32().Should().Be(26);
    }

    [Fact]
    public async Task Apurar_DuasRecusasEmOrdemInversa_OrdenaPorInscricao()
    {
        Guid segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");
        await PrepararAsync();
        _cenario.Inscricoes.ObterResumosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns([InscricoesDaApuracaoTests.Resumo(segunda), InscricoesDaApuracaoTests.Resumo(_inscricao)]);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[]);
        Result<ApuracaoParcialDaHomologacao> resultado = await _cenario.Servico().ApurarComRecusasPorInscricaoAsync(
            _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [segunda, _inscricao], CenarioDosProdutosPrevistos.Agora);
        resultado.Value!.NaoApuradas.Select(static item => item.InscricaoId).Should().Equal(_inscricao, segunda);
    }

    [Fact]
    public async Task Apurar_FalhasGeraisAcumuladas_MantemCamposECausasNaMesmaOrdem()
    {
        AlternativaDeCondicoes alternativa = CenarioDaApuracaoDaHomologacao.Alternativa(CenarioDaApuracaoDaHomologacao.Condicao(2024, true));
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(alternativa), [_cenario.Preliminar], false);
        Result<ApuracaoParcialDaHomologacao> parcial = await ApurarAsync();
        Result<PropostasDaHomologacao> estrita = await EstritaAsync();
        parcial.Errors.Should().Equal(estrita.Errors);
        parcial.Errors.Should().HaveCountGreaterThan(1);
    }

    [Fact]
    public async Task Apurar_ListaVaziaEConfirmacaoDoInepSemEtapa_RetornaAsMesmasRecusasGerais()
    {
        AlternativaDeCondicoes alternativa = CenarioDaApuracaoDaHomologacao.Alternativa(CenarioDaApuracaoDaHomologacao.Condicao(2024, true));
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(alternativa), [_cenario.Preliminar], false);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        Result<ApuracaoParcialDaHomologacao> vazia = await ApurarIdentificadoresAsync([]);
        Result<ApuracaoParcialDaHomologacao> todas = await ApurarIdentificadoresAsync(null);
        vazia.IsFailure.Should().BeTrue();
        vazia.Errors.Should().Equal(todas.Errors);
        vazia.Errors.Should().Contain(item => item.Error.Code == HomologacaoDasInscricoesErrorCodes.ConfirmacaoDoInepSemNotaDoEnem);
    }

    [Fact]
    public async Task Apurar_ListaVaziaERegraValida_RetornaPropostasERecusasVazias()
    {
        await _cenario.PrepararAsync(Regra(), [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        Result<ApuracaoParcialDaHomologacao> resultado = await ApurarIdentificadoresAsync([]);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Propostas.Propostas.Should().BeEmpty();
        resultado.Value.NaoApuradas.Should().BeEmpty();
    }

    private Task<Result<ApuracaoParcialDaHomologacao>> ApurarIdentificadoresAsync(IReadOnlyCollection<Guid>? identificadores) =>
        _cenario.Servico().ApurarComRecusasPorInscricaoAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar),
            _cenario.NumeroDaVersao, identificadores, CenarioDosProdutosPrevistos.Agora);

    [Fact]
    public void Criar_PropostasNulas_RecusaArgumento()
    {
        Action criar = () => _ = new ApuracaoParcialDaHomologacao(null!, []);
        criar.Should().Throw<ArgumentNullException>().WithParameterName("propostas");
    }

    [Fact]
    public async Task Criar_InscricoesNaoApuradasNulas_RecusaArgumento()
    {
        await PrepararAsync();
        Evidencias([EvidenciaDoRetornoDoInep.ComResultado(2024)]);
        PropostasDaHomologacao propostas = (await EstritaAsync()).Value!;
        Action criar = () => _ = new ApuracaoParcialDaHomologacao(propostas, null!);
        criar.Should().Throw<ArgumentNullException>().WithParameterName("naoApuradas");
    }

    [Fact]
    public void Criar_CausaNula_RecusaArgumento()
    {
        Action criar = () => _ = new InscricaoNaoApurada(_inscricao, null!);
        criar.Should().Throw<ArgumentNullException>().WithParameterName("causa");
    }

    private RespostasLidasParaOEnquadramento LidaComNascimento(Guid id) => new(id, 1, FormularioDaInscricao.Reidratar(_cenario.VersaoId,
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement> { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement("2000-01-01") },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio,
        new Dictionary<string, DateOnly> { ["FAIXA_ETARIA"] = new(2026, 1, 1) }));

    private async Task PrepararEnquadramentoAsync(Guid segunda, string dado = "MODALIDADE")
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(CenarioDaApuracaoDaHomologacao.Alternativa(
            CenarioDaApuracaoDaHomologacao.Condicao(2024, true, dado))), [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        _cenario.Inscricoes.ObterResumosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns([InscricoesDaApuracaoTests.Resumo(_inscricao) with { VersaoFormularioId = Guid.NewGuid() },
                InscricoesDaApuracaoTests.Resumo(segunda) with { VersaoFormularioId = _cenario.VersaoId }]);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[new(_inscricao, [EvidenciaDoRetornoDoInep.ComResultado(2024)]),
                new(segunda, [EvidenciaDoRetornoDoInep.ComResultado(2024)])]);
        _cenario.LeitorDasRespostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidasParaOEnquadramento>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(Lida)]);
    }

    private RespostasLidasParaOEnquadramento Lida(Guid id) => new(id, 1, FormularioDaInscricao.Reidratar(_cenario.VersaoId,
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio));

    private Task<Result<ApuracaoParcialDaHomologacao>> ApurarDuasAsync(Guid segunda) => _cenario.Servico().ApurarComRecusasPorInscricaoAsync(
        _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [_inscricao, segunda], CenarioDosProdutosPrevistos.Agora);

    private Task<Result<PropostasDaHomologacao>> EstritaDuasAsync(Guid segunda) => _cenario.Servico().ApurarAsync(
        _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [_inscricao, segunda], CenarioDosProdutosPrevistos.Agora);

    private async Task PrepararAsync()
    {
        await _cenario.PrepararAsync(Regra(), [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        Selecionar();
    }

    private static RegraDeHomologacaoDasInscricoes Regra() => CenarioDaApuracaoDaHomologacao.Regra(
        CenarioDaApuracaoDaHomologacao.Alternativa(CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", 2024, "SEM_RESULTADO", null).Value!));

    private void Selecionar() => _cenario.Inscricoes.ObterResumosAsync(_cenario.ProcessoId,
        Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
        .Returns([InscricoesDaApuracaoTests.Resumo(_inscricao)]);

    private void Evidencias(EvidenciaDoRetornoDoInep[] evidencias) =>
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[new(_inscricao, evidencias)]);

    private Task<Result<ApuracaoParcialDaHomologacao>> ApurarAsync() => _cenario.Servico().ApurarComRecusasPorInscricaoAsync(
        _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [_inscricao], CenarioDosProdutosPrevistos.Agora);

    private Task<Result<PropostasDaHomologacao>> EstritaAsync() => _cenario.Servico().ApurarAsync(
        _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [_inscricao], CenarioDosProdutosPrevistos.Agora);
}
