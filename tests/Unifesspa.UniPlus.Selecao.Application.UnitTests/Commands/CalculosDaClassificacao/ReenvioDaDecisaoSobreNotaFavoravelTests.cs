namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CalculosDaClassificacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class ReenvioDaDecisaoSobreNotaFavoravelTests
{
    private readonly CenarioDaBancaQueJulga _cenario = new();
    private readonly ProdutoDaFase _produto = ProdutoDaFase.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly INotasDaDecisaoDeRecurso _repositorio = Substitute.For<INotasDaDecisaoDeRecurso>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly IInscritosDaEdicaoDoEnem _inscritos = Substitute.For<IInscritosDaEdicaoDoEnem>();
    private readonly ILeitorDaEvidenciaDoRetornoDoInep _evidencias = Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>();
    private readonly IAvaliacoesDaEtapaReader _avaliacoes = Substitute.For<IAvaliacoesDaEtapaReader>();
    private readonly ILeitorDosConflitosDoRetornoDoInep _conflitos = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();

    public ReenvioDaDecisaoSobreNotaFavoravelTests()
    {
        _usuario.Issuer.Returns("emissor");
        _usuario.UserId.Returns("conta");
    }

    [Fact]
    public async Task Handle_DecisaoFavoravelComNotas_RegistraAplicacaoEReenvio()
    {
        (_, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        PrepararNotas(curso);
        ReenviarDecisaoSobreNotaCommand comando = await PrepararComandoAsync();
        Result<ReenvioDaDecisaoSobreNotaDto> resultado = await ExecutarAsync(comando, edital);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Resultado.Codigo.Should().Be("APLICADA");
        resultado.Value.Causa.Should().BeNull();
        _repositorio.Received(1).Adicionar(Arg.Is<NotasDaDecisaoDeRecurso>(n => n.Avaliacoes.Count == 1
            && n.Avaliacoes[0].OfertaCursoId == curso && n.Lancamentos.Count == 5),
            Arg.Is<DecisaoComNotaProcessada>(m => m.DecisaoId == comando.DecisaoId));
        _repositorio.Received(1).Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
        ConferirReenvio(comando, ResultadoDoReenvioDaDecisao.Aplicada, null);
        await _unidade.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_DecisaoFavoravelComConflitoDoInep_RegistraImpedimento()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        PrepararConflito(conflito, curso);
        ReenviarDecisaoSobreNotaCommand comando = await PrepararComandoAsync();
        Result<ReenvioDaDecisaoSobreNotaDto> resultado = await ExecutarAsync(comando, edital);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Resultado.Codigo.Should().Be("IMPEDIDA");
        resultado.Value.Causa!.Codigo.Should().Be("CONFLITO_DO_INEP");
        _repositorio.DidNotReceive().Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
        ConferirReenvio(comando, ResultadoDoReenvioDaDecisao.Impedida, CausaDaDecisaoPorAplicar.ConflitoDoInep);
        await _unidade.Received(1).SalvarAlteracoesAsync(default);
    }

    private void PrepararNotas(Guid curso)
    {
        _inscritos.ListarEdicoesDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(["2025"]);
        _inscritos.ListarCursosDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([curso]);
        _evidencias.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns([new(_cenario.Julgamento.InscricaoId, [EvidenciaDoRetornoDoInep.SemResultado(2025)])]);
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([], []));
    }

    private void PrepararConflito(ConflitoDoRetornoDoInep conflito, Guid curso)
    {
        LinhaDoConflito primeira = conflito.Linhas[0];
        LinhaDoConflito segunda = primeira with { Id = Guid.NewGuid(), NumeroDaLinha = 2, Notas = [.. primeira.Notas.Select(n => n with { Nota = n.Nota + 1 })] };
        conflito = conflito with { Inscricao = conflito.Inscricao with { Id = _cenario.Julgamento.InscricaoId }, CursosAtuais = [curso], Decisoes = [], Linhas = [primeira, segunda] };
        _inscritos.ListarEdicoesDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(["2024"]);
        _evidencias.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns([new(_cenario.Julgamento.InscricaoId, [EvidenciaDoRetornoDoInep.ConflitoPendente(2024)])]);
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([], [new(_cenario.Julgamento.InscricaoId, EdicaoDoEnemDaNota.De("2024"))]));
        _conflitos.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "2024", Arg.Any<CancellationToken>()).Returns([conflito]);
    }

    private async Task<ReenviarDecisaoSobreNotaCommand> PrepararComandoAsync()
    {
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(_cenario, SentidoDoMotivo.Favoravel);
        Guid processo = _cenario.Julgamento.ProcessoSeletivoId;
        Guid decisao = _cenario.Julgamento.Decisao!.Id;
        _repositorio.ObterJulgamentoDaDecisaoAsync(processo, decisao, default).Returns(_cenario.Julgamento.Id);
        _repositorio.ObterJulgamentoAsync(processo, _cenario.Julgamento.Id, default).Returns(_cenario.Julgamento);
        return new(processo, new(_produto.Id, _cenario.VersaoRegente.Id, new UnidadeDaFase(Guid.NewGuid(), Guid.NewGuid())), decisao);
    }

    private Task<Result<ReenvioDaDecisaoSobreNotaDto>> ExecutarAsync(ReenviarDecisaoSobreNotaCommand comando, ConfiguracaoPublicada edital)
    {
        ConfiguracaoVigenteDoProcesso configuracoes = Configuracoes(edital);
        LeituraDoContextoDasNotas leitura = new(configuracoes, _inscritos, _evidencias, new(_avaliacoes, _conflitos));
        AplicacaoDaDecisaoSobreNota aplicacao = new(_cenario.Processos, _repositorio, leitura);
        ReenvioDaDecisaoSobreNotaDoProcesso servico = new(_cenario.Processos, configuracoes, _repositorio, aplicacao, _unidade, _cenario.Relogio);
        return ReenviarDecisaoSobreNotaCommandHandler.Handle(comando, servico, _usuario, default);
    }

    private ConfiguracaoVigenteDoProcesso Configuracoes(ConfiguracaoPublicada edital)
    {
        FaseCronograma fase = CenarioDoDefinitivoDaClassificacao.Decidindo(CenarioDoDefinitivoDaClassificacao.FaseDoResultado(_produto));
        CronogramaDeclarado cronograma = new(edital.Cronograma.Localidade, edital.Cronograma.AlgoritmoContagemPrazo,
            [.. edital.Cronograma.CronogramaFases, fase], edital.Cronograma.ConferenciasDasBancas);
        ConfiguracaoPublicada configuracao = new(cronograma,
            new AvaliacaoDeclarada([ConfiguracaoComConsultaAoInepDeTeste.EtapaDaNota()], [], edital.Avaliacao.Classificacao),
            edital.Vagas, edital.Exigencias, edital.Coleta, edital.DivulgacaoETaxa, edital.IdentificadorLegivel);
        IRegistroCodecsEnvelope codec = Substitute.For<IRegistroCodecsEnvelope>();
        EnvelopeReidratado original = new EnvelopeCodec().Reidratar(_cenario.VersaoRegente).Value!;
        codec.LeAVersao(Arg.Any<string>()).Returns(true);
        codec.Reidratar(_cenario.VersaoRegente).Returns(Result<EnvelopeReidratado>.Success(new(configuracao, original.Dados,
            original.HashDocumento, original.FusoHorario, original.Retificacao, original.Conformidade, original.DadosDeCatalogo)));
        return new(_cenario.Processos, codec);
    }

    private void ConferirReenvio(ReenviarDecisaoSobreNotaCommand comando, ResultadoDoReenvioDaDecisao resultado, CausaDaDecisaoPorAplicar? causa)
    {
        _repositorio.Received(1).Adicionar(Arg.Is<ReenvioDaDecisaoSobreNota>(r => r.DecisaoId == comando.DecisaoId
            && r.ReenviadaPorEmissor == "emissor" && r.ReenviadaPorContaId == "conta" && r.Resultado == resultado && r.Causa == causa));
        _repositorio.Received(1).Adicionar(Arg.Any<ReenvioDaDecisaoSobreNota>());
    }
}
