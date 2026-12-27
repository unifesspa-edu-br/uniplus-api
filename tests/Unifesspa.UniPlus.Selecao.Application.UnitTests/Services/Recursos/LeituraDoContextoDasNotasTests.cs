namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class LeituraDoContextoDasNotasTests
{
    private readonly CenarioDaBancaQueJulga _cenario = new();
    private readonly IInscritosDaEdicaoDoEnem _inscritos = Substitute.For<IInscritosDaEdicaoDoEnem>();
    private readonly ILeitorDaEvidenciaDoRetornoDoInep _evidencias = Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>();
    private readonly IAvaliacoesDaEtapaReader _avaliacoes = Substitute.For<IAvaliacoesDaEtapaReader>();
    private readonly ILeitorDosConflitosDoRetornoDoInep _conflitos = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
    private readonly EdicaoDoEnemDaNota _edicao = EdicaoDoEnemDaNota.De("2024");

    [Fact]
    public async Task LerAsync_EdicaoIndicadaENaoIndicada_RetornaSomenteIndicada()
    {
        PrepararEvidencias(EvidenciaDoRetornoDoInep.SemResultado(2024), EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2025));
        ContextoDasNotasDaProposta resultado = (await LerAsync()).Value!;
        resultado.EdicoesIndicadas.Should().Equal(_edicao);
        resultado.Avaliacoes.Should().BeEmpty();
    }

    [Fact]
    public async Task LerAsync_ComAvaliacao_PreservaNotaPreliminarEVigente()
    {
        (_, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        AvaliacaoVigente nota = new(_cenario.Julgamento.InscricaoId, curso, "TECNOLOGICA", _edicao, SituacaoDaAvaliacao.Apurada, null, []);
        PrepararEvidencias(EvidenciaDoRetornoDoInep.ComResultado(2024));
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new AvaliacoesDaEtapaLidas([nota], []));
        AvaliacaoParaProposta resultado = (await LerAsync(edital)).Value!.Avaliacoes.Should().ContainSingle().Which;
        resultado.Preliminar.Should().BeSameAs(nota);
        resultado.Vigente.Should().BeSameAs(nota);
        resultado.Pesos.Should().NotBeEmpty();
    }

    [Fact]
    public async Task LerAsync_IndicadaSemLinha_RetornaCursoSemAvaliacao()
    {
        (_, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        PrepararEvidencias(EvidenciaDoRetornoDoInep.SemResultado(2024));
        _inscritos.ListarCursosDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([curso]);
        AvaliacaoParaProposta resultado = (await LerAsync(edital)).Value!.Avaliacoes.Should().ContainSingle().Which;
        resultado.Preliminar.Should().BeNull();
        resultado.Vigente.Should().BeNull();
        resultado.TodasAsLinhasEliminadasNoCurso.Should().BeFalse();
    }

    [Fact]
    public async Task LerAsync_VariasEdicoes_LeCursosDaInscricaoUmaVez()
    {
        (_, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        PrepararEvidencias(EvidenciaDoRetornoDoInep.SemResultado(2024), EvidenciaDoRetornoDoInep.SemResultado(2025));
        _inscritos.ListarEdicoesDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(["2024", "2025"]);
        _inscritos.ListarCursosDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([curso]);
        ContextoDasNotasDaProposta resultado = (await LerAsync(edital)).Value!;
        resultado.Avaliacoes.Select(a => a.Edicao).Should().BeEquivalentTo([_edicao, EdicaoDoEnemDaNota.De("2025")]);
        await _inscritos.Received(1).ListarCursosDaInscricaoAsync(_cenario.Julgamento.ProcessoSeletivoId, _cenario.Julgamento.InscricaoId, Arg.Any<CancellationToken>());
        await _inscritos.DidNotReceive().ListarAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LerAsync_ConflitoDoInep_ConsideraEliminacaoDasLinhas(bool eliminadas)
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo(eliminadas);
        PrepararConflitoComDuasLinhas(conflito, curso);
        Result<ContextoDasNotasDaProposta> resultado = await LerAsync(edital);
        if (!eliminadas) { resultado.Value!.Impedimento!.Code.Should().Be(JulgamentoDeRecursoErrorCodes.ConflitoDoInep); return; }
        resultado.Value!.Avaliacoes.Should().ContainSingle().Which.TodasAsLinhasEliminadasNoCurso.Should().BeTrue();
    }

    [Fact]
    public async Task Propor_ConflitoDoInep_RecusaJuntoComNotaInvalida()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        PrepararConflitoComDuasLinhas(conflito, curso);
        ContextoDasNotasDaProposta contexto = (await LerAsync(edital)).Value!;
        NotaInformadaNaProposta nota = new("2024", "INVALIDA", -1m, null);
        Result<PropostaDoJulgamento> resultado = _cenario.Julgamento.Propor(new(new(_cenario.Presidencia.Pessoa, _cenario.Banca.LugaresNoDia(2),
            JulgamentoDecididoDeTeste.Regra(), BancaDeTeste.Dia(2)), new(CenarioDaBancaQueJulga.FimDoPrazo, 0)), new([nota]), contexto);
        resultado.Errors.Select(e => e.Error.Code).Should().Contain([JulgamentoDeRecursoErrorCodes.ConflitoDoInep,
            JulgamentoDeRecursoErrorCodes.NotaDeAreaInvalida, JulgamentoDeRecursoErrorCodes.NotaInvalida, JulgamentoDeRecursoErrorCodes.NotaComSituacaoInvalida]);
    }

    [Fact]
    public async Task LerAsync_ProcessoSemEtapaDoEnem_DeclaraImpedimento()
    {
        (_, ConfiguracaoPublicada edital, _) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        Result<ContextoDasNotasDaProposta> resultado = await CriarLeitura(edital, false).LerAsync(
            _cenario.Julgamento.ProcessoSeletivoId, _cenario.Julgamento.InscricaoId, _cenario.Relogio.GetUtcNow(), default);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Impedimento!.Code.Should().Be(JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota);
        resultado.Value.Impedimento.Message.Should().Contain("não usa a nota do ENEM");
    }

    [Fact]
    public async Task Propor_ProcessoSemEtapaDoEnem_ReuneImpedimentoERepeticao()
    {
        (_, ConfiguracaoPublicada edital, _) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        ContextoDasNotasDaProposta contexto = (await CriarLeitura(edital, false).LerAsync(
            _cenario.Julgamento.ProcessoSeletivoId, _cenario.Julgamento.InscricaoId, _cenario.Relogio.GetUtcNow(), default)).Value!;
        NotaInformadaNaProposta nota = new("2025", Unifesspa.UniPlus.Regras.Services.AreaDoEnem.Redacao, 500m, SituacaoDaProvaNoEnem.Presente);
        Result<PropostaDoJulgamento> resultado = _cenario.Julgamento.Propor(new(new(_cenario.Presidencia.Pessoa, _cenario.Banca.LugaresNoDia(2),
            JulgamentoDecididoDeTeste.Regra(), BancaDeTeste.Dia(2)), new(CenarioDaBancaQueJulga.FimDoPrazo, 0)), new([nota, nota]), contexto);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota, JulgamentoDeRecursoErrorCodes.NotaRepetida);
    }

    private void PrepararConflitoComDuasLinhas(ConflitoDoRetornoDoInep conflito, Guid curso)
    {
        LinhaDoConflito segunda = CriarSegundaLinhaDoConflito(conflito.Linhas[0]);
        conflito = conflito with
        {
            Inscricao = conflito.Inscricao with { Id = _cenario.Julgamento.InscricaoId },
            CursosAtuais = [curso],
            Decisoes = [],
            Linhas = [conflito.Linhas[0], segunda]
        };
        PrepararConflito(conflito);
    }

    private static LinhaDoConflito CriarSegundaLinhaDoConflito(LinhaDoConflito primeira) => primeira with
    {
        Id = Guid.NewGuid(),
        NumeroDaLinha = 2,
        Notas = [.. primeira.Notas.Select(n => n with { Nota = n.Nota + 1 })]
    };

    private void PrepararConflito(ConflitoDoRetornoDoInep conflito)
    {
        PrepararEvidencias(EvidenciaDoRetornoDoInep.ConflitoPendente(2024));
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([], [new(_cenario.Julgamento.InscricaoId, _edicao)]));
        _conflitos.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "2024", Arg.Any<CancellationToken>()).Returns([conflito]);
    }

    private void PrepararEvidencias(params EvidenciaDoRetornoDoInep[] evidencias)
    {
        _inscritos.ListarEdicoesDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(["2024"]);
        _evidencias.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns([new(_cenario.Julgamento.InscricaoId, evidencias)]);
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([], []));
    }

    private Task<Result<ContextoDasNotasDaProposta>> LerAsync(ConfiguracaoPublicada? edital = null)
    {
        edital ??= ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo().Item2;
        return CriarLeitura(edital).LerAsync(_cenario.Julgamento.ProcessoSeletivoId, _cenario.Julgamento.InscricaoId, _cenario.Relogio.GetUtcNow(), default);
    }

    private LeituraDoContextoDasNotas CriarLeitura(ConfiguracaoPublicada edital, bool comEtapa = true)
    {
        ConfiguracaoPublicada configuracao = new(edital.Cronograma,
            new AvaliacaoDeclarada(comEtapa ? [ConfiguracaoComConsultaAoInepDeTeste.EtapaDaNota()] : [], [], edital.Avaliacao.Classificacao),
            edital.Vagas, edital.Exigencias, edital.Coleta, edital.DivulgacaoETaxa, edital.IdentificadorLegivel);
        IRegistroCodecsEnvelope codec = Substitute.For<IRegistroCodecsEnvelope>();
        EnvelopeReidratado original = new EnvelopeCodec().Reidratar(_cenario.VersaoRegente).Value!;
        codec.LeAVersao(Arg.Any<string>()).Returns(true);
        codec.Reidratar(_cenario.VersaoRegente).Returns(Result<EnvelopeReidratado>.Success(new(configuracao, original.Dados,
            original.HashDocumento, original.FusoHorario, original.Retificacao, original.Conformidade, original.DadosDeCatalogo)));
        return new(new(_cenario.Processos, codec), _inscritos, _evidencias, new(_avaliacoes, _conflitos));
    }
}
