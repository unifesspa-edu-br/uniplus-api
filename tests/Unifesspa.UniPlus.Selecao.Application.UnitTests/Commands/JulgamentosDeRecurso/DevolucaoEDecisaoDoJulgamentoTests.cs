namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A devolução da proposta e a decisão do recurso: o que cada uma grava, as recusas que saem juntas e o que se cifra.</summary>
public sealed class DevolucaoEDecisaoDoJulgamentoTests
{
    private CenarioDaBancaQueJulga _cenario = new(tipo: TipoMotivoDeDecisao.AnaliseDocumental);

    [Fact(DisplayName = "A consulta não oferece o motivo de falta de envio")]
    public async Task Consulta_MotivoDeFaltaDeEnvio_NaoOferece()
    {
        MotivoDeDecisaoDoProcesso falta = MotivoDeFaltaDeEnvio();
        MotivoDeDecisaoDoProcesso outro = _cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        _cenario.Escolher(falta, outro);

        IEnumerable<Guid> motivos = (await _cenario.ConsultarAsync()).ValorEsperado().MotivosAceitos.Select(static motivo => motivo.Id);

        motivos.Should().Equal(outro.MotivoDeDecisaoOrigemId);
    }

    [Fact(DisplayName = "A decisão com motivo de falta de envio é recusada sem gravação")]
    public async Task Decisao_MotivoDeFaltaDeEnvio_RecusaSemGravar()
    {
        MotivoDeDecisaoDoProcesso falta = MotivoDeFaltaDeEnvio();
        _cenario.Escolher(falta);
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        _cenario.Cifrador.ClearReceivedCalls();
        _cenario.UnidadeDeTrabalho.ClearReceivedCalls();

        Result<ReciboDaDecisaoDoRecursoDto> resultado = await _cenario.DecidirAsync(falta.MotivoDeDecisaoOrigemId);

        Recusas(resultado.Errors).Should().Equal(("motivoId", ParecerDaBancaErrorCodes.MotivoInvalido));
        _cenario.Julgamento.Decisao.Should().BeNull();
        ConferirNadaCifradoNemGravado();
    }

    [Fact(DisplayName = "Uma só pessoa não decide com o motivo de falta de envio")]
    public async Task DecisaoPorUmaPessoa_MotivoDeFaltaDeEnvio_RecusaSemGravar()
    {
        _cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa(TipoMotivoDeDecisao.AnaliseDocumental);
        MotivoDeDecisaoDoProcesso falta = MotivoDeFaltaDeEnvio();
        _cenario.Escolher(falta);
        _cenario.Entregar(_cenario.Presidencia);
        _cenario.Propor();
        _cenario.Cifrador.ClearReceivedCalls();
        _cenario.UnidadeDeTrabalho.ClearReceivedCalls();

        Result<ReciboDaDecisaoDoRecursoDto> resultado = await _cenario.DecidirAsync(falta.MotivoDeDecisaoOrigemId);

        Recusas(resultado.Errors).Should().Equal(("motivoId", ParecerDaBancaErrorCodes.MotivoInvalido));
        _cenario.Julgamento.Decisao.Should().BeNull();
        ConferirNadaCifradoNemGravado();
    }

    [Fact(DisplayName = "A consulta apresenta o motivo de falta de envio de uma decisão já gravada")]
    public async Task Consulta_DecisaoGravadaComMotivoDeFaltaDeEnvio_ApresentaMotivo()
    {
        MotivoDeDecisaoDoProcesso falta = MotivoDeFaltaDeEnvio();
        MotivoDeDecisaoDoProcesso outro = _cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        _cenario.Escolher(falta, outro);
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        (await _cenario.DecidirAsync(outro.MotivoDeDecisaoOrigemId)).ValorEsperado();
        DecisaoDeRecurso decisao = _cenario.Julgamento.Decisao!;
        decisao.GuardarCifrado([1], [2]);
        decisao.Restaurar(SentidoDoMotivo.Desfavoravel, falta.MotivoDeDecisaoOrigemId, null, []);

        JulgamentoDeRecursoParaABancaDto consulta = (await _cenario.ConsultarAsync()).ValorEsperado();

        consulta.DecisaoDoRecurso!.Motivo.Id.Should().Be(falta.MotivoDeDecisaoOrigemId);
        consulta.MotivosAceitos.Select(static motivo => motivo.Id).Should().Equal(outro.MotivoDeDecisaoOrigemId);
    }

    [Fact(DisplayName = "A devolução grava a justificativa cifrada, em nome de quem conduz, no instante lido depois das travas")]
    public async Task Devolucao_Registrada()
    {
        PropostaDoJulgamento proposta = _cenario.Propor();
        _cenario.Atua(_cenario.Vice);

        ReciboDaDevolucaoDaPropostaDto recibo = (await _cenario.DevolverAsync($"  {CenarioDaBancaQueJulga.Justificativa}  ")).ValorEsperado();

        DevolucaoDaProposta devolucao = proposta.Devolucao!;
        (devolucao.Id, devolucao.DevolvidaPorContaId, devolucao.DevolvidaEm, devolucao.Justificativa)
            .Should().Be((recibo.Id, "vice", _cenario.Relogio.GetUtcNow(), CenarioDaBancaQueJulga.JustificativaCifrada));
        await ConferirCifradoAsync(CenarioDaBancaQueJulga.Justificativa);
        await _cenario.Acesso.Received(1).AvaliarAsync(
            PermissaoSelecao.RecursosPresidirJulgamento.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A proposta votada favoravelmente que não melhora o resultado não se defere, e se devolve")]
    public async Task FavoravelSemMelhora_SoDevolve()
    {
        PropostaDoJulgamento proposta = await AprovarSemMelhoraAsync();
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Favoravel);
        _cenario.Escolher(motivo);

        _cenario.UnidadeDeTrabalho.ClearReceivedCalls();

        DomainError recusa = (await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).Errors.Should().ContainSingle().Subject.Error;

        (recusa.Code, recusa.Message).Should().Be((JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora, DetalheSemMelhora));
        ConferirNadaCifradoNemGravado();
        (_cenario.Julgamento.PropostaAtual, _cenario.Julgamento.Decisao, proposta.Votos.Count).Should().Be((proposta, null, 2));
        (await _cenario.DevolverAsync()).IsSuccess.Should().BeTrue();
        proposta.Devolucao.Should().NotBeNull();
    }

    [Fact(DisplayName = "A decisão sai no sentido apurado, com o motivo escolhido e a justificativa cifrada")]
    public async Task Decisao_Registrada()
    {
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        _cenario.Escolher(motivo);
        PropostaDoJulgamento proposta = await _cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        _cenario.Atua(_cenario.Vice);

        ReciboDaDecisaoDoRecursoDto recibo = (await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).ValorEsperado();

        DecisaoDeRecurso decisao = _cenario.Julgamento.Decisao!;
        (decisao.Id, decisao.PropostaId, decisao.Sentido, decisao.MotivoId, decisao.DecididaPorContaId)
            .Should().Be((recibo.Id, proposta.Id, SentidoDoMotivo.Desfavoravel, motivo.MotivoDeDecisaoOrigemId, "vice"));
        (decisao.DecididaEm, decisao.Justificativa).Should().Be((_cenario.Relogio.GetUtcNow(), CenarioDaBancaQueJulga.JustificativaCifrada));
        await ConferirCifradoAsync(CenarioDaBancaQueJulga.Justificativa);
    }

    [Fact(DisplayName = "A decisão desfavorável grava os itens do edital sem os entregar ao cifrador da justificativa")]
    public async Task Decisao_ComItensDoEdital()
    {
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        _cenario.Escolher(motivo);
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);

        (await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId, itens: ["9.2.1", "3.8"])).ValorEsperado();

        _cenario.Julgamento.Decisao!.ItensDoEdital.Should().Equal("9.2.1", "3.8");
        await ConferirCifradoAsync(CenarioDaBancaQueJulga.Justificativa);
    }

    [Fact(DisplayName = "A decisão favorável com itens do edital é recusada, e nada se cifra nem se grava")]
    public async Task Decisao_FavoravelComItens_Recusa()
    {
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Favoravel);
        _cenario.Escolher(motivo);
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Favoravel);
        _cenario.UnidadeDeTrabalho.ClearReceivedCalls();

        Result<ReciboDaDecisaoDoRecursoDto> resultado = await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId, itens: ["3.8"]);

        Recusas(resultado.Errors).Should().Equal(("itensDoEdital", ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos));
        ConferirNadaCifradoNemGravado();
    }

    [Fact(DisplayName = "A decisão aceita os motivos que a consulta oferece, e só eles")]
    public async Task Decisao_AceitaOsMotivosDaConsulta()
    {
        MotivoDeDecisaoDoProcesso deferimento = _cenario.Motivo(SentidoDoMotivo.Favoravel);
        MotivoDeDecisaoDoProcesso indeferimento = _cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        MotivoDeDecisaoDoProcesso deOutroTipo = _cenario.Motivo(SentidoDoMotivo.Favoravel, TipoMotivoDeDecisao.HomologacaoDasInscricoes);
        MotivoDeDecisaoDoProcesso deOutraFase = _cenario.Motivo(SentidoDoMotivo.Favoravel, lugar: LugarDaDecisao.DaFase(Guid.CreateVersion7()));
        _cenario.Escolher(deferimento, indeferimento, deOutroTipo, deOutraFase);
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Favoravel);
        IEnumerable<Guid> oferecidos = (await _cenario.ConsultarAsync()).ValorEsperado().MotivosAceitos.Select(static motivo => motivo.Id);

        oferecidos.Should().BeEquivalentTo([deferimento.MotivoDeDecisaoOrigemId, indeferimento.MotivoDeDecisaoOrigemId]);
        await ConferirRecusaDoMotivoAsync(deOutroTipo, JulgamentoDeRecursoErrorCodes.MotivoNaoAceito);
        await ConferirRecusaDoMotivoAsync(deOutraFase, JulgamentoDeRecursoErrorCodes.MotivoNaoAceito);
        await ConferirRecusaDoMotivoAsync(indeferimento, JulgamentoDeRecursoErrorCodes.MotivoIncoerente);
        (await _cenario.DecidirAsync(deferimento.MotivoDeDecisaoOrigemId)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Decidir de novo o julgamento decidido é recusado, e a decisão gravada não muda")]
    public async Task DecidirDeNovo_Recusa()
    {
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Favoravel);
        _cenario.Escolher(motivo);
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Favoravel);
        ReciboDaDecisaoDoRecursoDto recibo = (await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).ValorEsperado();

        Result<ReciboDaDecisaoDoRecursoDto> repetida = await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId);

        repetida.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.JulgamentoConcluido);
        _cenario.Julgamento.Decisao!.Id.Should().Be(recibo.Id);
    }

    [Fact(DisplayName = "As recusas independentes da devolução saem juntas, e nada se cifra nem se grava")]
    public async Task Devolucao_RecusasJuntas()
    {
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Favoravel);
        _cenario.Receber(BancaDeTeste.Dia(5));
        _cenario.UnidadeDeTrabalho.ClearReceivedCalls();

        Result<ReciboDaDevolucaoDaPropostaDto> resultado = await _cenario.DevolverAsync("   ");

        Recusas(resultado.Errors).Should().Equal(
            (null, JulgamentoDeRecursoErrorCodes.PrazoEmCurso),
            (null, JulgamentoDeRecursoErrorCodes.VotacaoEncerrada),
            ("justificativa", JulgamentoDeRecursoErrorCodes.JustificativaInvalida));
        ConferirNadaCifradoNemGravado();
    }

    [Fact(DisplayName = "Antes da votação encerrada, a decisão junta o prazo, a votação em curso, o motivo e a justificativa")]
    public async Task Decisao_RecusasJuntasComVotacaoAberta()
    {
        _cenario.Propor();
        _cenario.Receber(BancaDeTeste.Dia(5));

        Result<ReciboDaDecisaoDoRecursoDto> resultado = await _cenario.DecidirAsync(Guid.CreateVersion7(), new string('a', 2001));

        Recusas(resultado.Errors).Should().Equal(
            (null, JulgamentoDeRecursoErrorCodes.PrazoEmCurso),
            (null, JulgamentoDeRecursoErrorCodes.VotacaoEmCurso),
            ("motivoId", JulgamentoDeRecursoErrorCodes.MotivoNaoAceito),
            ("justificativa", JulgamentoDeRecursoErrorCodes.JustificativaInvalida));
        ConferirNadaCifradoNemGravado();
    }

    [Fact(DisplayName = "Depois da votação, a decisão junta o prazo, a falta de melhora, o motivo incoerente e a justificativa")]
    public async Task Decisao_RecusasJuntasComVotacaoEncerrada()
    {
        await AprovarSemMelhoraAsync();
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        _cenario.Escolher(motivo);
        _cenario.Receber(BancaDeTeste.Dia(5));
        _cenario.UnidadeDeTrabalho.ClearReceivedCalls();

        Result<ReciboDaDecisaoDoRecursoDto> resultado = await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId, justificativa: null);

        Recusas(resultado.Errors).Should().Equal(
            (null, JulgamentoDeRecursoErrorCodes.PrazoEmCurso),
            (null, JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora),
            ("motivoId", JulgamentoDeRecursoErrorCodes.MotivoIncoerente),
            ("justificativa", JulgamentoDeRecursoErrorCodes.JustificativaInvalida));
        ConferirNadaCifradoNemGravado();
    }

    [Theory(DisplayName = "Sem proposta, ou com outra que não a informada, devolver e decidir são recusados")]
    [InlineData(false, JulgamentoDeRecursoErrorCodes.VotoSemProposta)]
    [InlineData(true, JulgamentoDeRecursoErrorCodes.PropostaMudou)]
    public async Task PropostaQueNaoEAAtual_Recusa(bool temProposta, string codigo)
    {
        if (temProposta) { _cenario.Propor(); }

        Result<ReciboDaDevolucaoDaPropostaDto> devolucao = await _cenario.DevolverAsync(propostaId: Guid.CreateVersion7());
        Result<ReciboDaDecisaoDoRecursoDto> decisao = await _cenario.DecidirAsync(motivoId: null, propostaId: Guid.CreateVersion7());

        devolucao.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
        Recusas(decisao.Errors).Should().Equal((null, codigo), ("motivoId", JulgamentoDeRecursoErrorCodes.MotivoNaoInformado));
    }

    [Theory(DisplayName = "Se outro ato gravou antes, a operação vira conflito e o que não foi gravado é descartado")]
    [InlineData(IJulgamentosDeRecurso.ChaveDaDevolucaoDaProposta)]
    [InlineData(IJulgamentosDeRecurso.ChaveDaDecisaoDoJulgamento)]
    public async Task OutroAtoGravouAntes_Conflito(string chave)
    {
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Favoravel);
        _cenario.Escolher(motivo);
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Favoravel);
        DbUpdateException violacao = new("erro", new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: chave));
        _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task>(_ => throw violacao);

        Result<ReciboDaDecisaoDoRecursoDto> resultado = await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("uniplus.concorrencia.conflito");
        _cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "A impressão dos pedidos não traz a justificativa nem o motivo")]
    public void Pedidos_NaoImprimemDadoProtegido()
    {
        AlvoDoAtoNoJulgamento alvo = new(_cenario.Julgamento.ProcessoSeletivoId, _cenario.Ato, _cenario.Julgamento.Id);
        Guid motivo = Guid.CreateVersion7();

        DevolverPropostaDoJulgamentoCommand devolucao = new(alvo, Guid.CreateVersion7(), CenarioDaBancaQueJulga.Justificativa);
        DecidirJulgamentoDeRecursoCommand decisao = new(
            alvo, new(Guid.CreateVersion7(), motivo, CenarioDaBancaQueJulga.Justificativa, ["item fictício"]));

        $"{devolucao} {decisao}".Should().NotContain(CenarioDaBancaQueJulga.Justificativa).And.NotContain(motivo.ToString())
            .And.NotContain("item fictício");
    }

    private const string DetalheSemMelhora =
        "O recurso seria deferido, mas o sistema ainda não registra a melhora do resultado. A decisão não foi gravada, e o recurso "
        + "continua aberto. Para dar razão ao recurso, deixe o julgamento aberto: quando o sistema passar a aceitar a correção, "
        + "devolva a proposta e registre outra, com a correção. Para indeferir: na banca que vota, devolva a proposta, registre "
        + "outra e vote de novo; na banca em que uma só pessoa decide, escolha um motivo desfavorável.";

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(IReadOnlyList<FieldError> recusas) =>
        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code));

    private MotivoDeDecisaoDoProcesso MotivoDeFaltaDeEnvio() =>
        MotivoDeDecisaoDoProcesso.Copiar(_cenario.Julgamento.ProcessoSeletivoId, _cenario.Julgamento.Contestada.Lugar,
            MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), "SEM_ENVIO",
                "Documentos não enviados", SubclassificacaoDaAnaliseDocumental.SemEnvio.Codigo(), SentidoDoMotivo.Desfavoravel)).ValorEsperado(),
            versaoDeEntrada: 1, justificativa: null);

    /// <summary>Uma proposta aprovada no julgamento da classificação, em que ela não melhora o resultado.</summary>
    private Task<PropostaDoJulgamento> AprovarSemMelhoraAsync()
    {
        _cenario = new(tipo: TipoMotivoDeDecisao.Classificacao);
        return _cenario.VotarPropostaAsync(SentidoDoMotivo.Favoravel);
    }

    private async Task ConferirRecusaDoMotivoAsync(MotivoDeDecisaoDoProcesso motivo, string codigo) =>
        (await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).Errors.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);

    private async Task ConferirCifradoAsync(string texto) => await _cenario.Cifrador.Received(1).CifrarAsync(
        Arg.Is<TextoSensivel>(cifrado => cifrado.ParaTexto() == texto), Arg.Any<CancellationToken>());

    private void ConferirNadaCifradoNemGravado()
    {
        _cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
        _cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }
}
