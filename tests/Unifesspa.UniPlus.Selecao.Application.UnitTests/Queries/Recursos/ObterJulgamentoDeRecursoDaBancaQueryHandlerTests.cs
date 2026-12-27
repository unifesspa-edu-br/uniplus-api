namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Recursos;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A consulta de um julgamento mostra à pessoa a própria participação e só a quantidade dos votos dos outros, sem dado de quem
/// recorreu nem de quem votou.
/// </summary>
public sealed class ObterJulgamentoDeRecursoDaBancaQueryHandlerTests
{
    private readonly CenarioDaBancaQueJulga _cenario = new();

    [Fact(DisplayName = "Antes da proposta, traz a decisão contestada e o prazo, sem votação, e a pessoa ainda não pode votar")]
    public async Task SemProposta()
    {
        JulgamentoDeRecursoParaABancaDto consulta = await ConsultarAsync();

        (consulta.Id, consulta.FimDoPrazoDeRecurso, consulta.Situacao.Codigo)
            .Should().Be((_cenario.Julgamento.Id, CenarioDaBancaQueJulga.FimDoPrazo, "PRONTO_PARA_JULGAR"));
        consulta.EncaminhadoEm.Should().Be(_cenario.Julgamento.EncaminhamentoAtual!.EncaminhadoEm);
        consulta.Decisao.Should().BeEquivalentTo(ProjecaoDoRecurso.Decisao(_cenario.Julgamento.Contestada));
        (consulta.Proposta, consulta.Votacao, consulta.DecisaoDoRecurso, consulta.UltimaDevolucao).Should().Be((null, null, null, null));
        (consulta.MinhaParticipacao.Funcao!.Codigo, consulta.MinhaParticipacao.Voto, consulta.MinhaParticipacao.PodeVotar).Should().Be(("PRESIDENCIA", null, false));
        Impedimentos(consulta).Should().Equal(JulgamentoDeRecursoErrorCodes.VotoSemProposta);
        await _cenario.Cifrador.DidNotReceive().DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Durante a votação, a pessoa vê o próprio voto, e dos outros só quantos votaram e quantos faltam")]
    public async Task VotacaoAberta()
    {
        CenarioDaBancaQueJulga cenario = new(tipo: TipoMotivoDeDecisao.AnaliseDocumental);
        PropostaDoJulgamento proposta = cenario.Propor();
        await cenario.VotarAsync(cenario.Integrante, "DESFAVORAVEL");
        await cenario.VotarAsync(cenario.Presidencia, "FAVORAVEL");

        JulgamentoDeRecursoParaABancaDto consulta = (await cenario.ConsultarAsync()).ValorEsperado();

        (consulta.Proposta!.Id, consulta.Proposta.Numero, consulta.Proposta.Melhora).Should().Be((proposta.Id, 1, true));
        (consulta.MinhaParticipacao.Funcao!.Codigo, consulta.MinhaParticipacao.Voto!.Codigo, consulta.MinhaParticipacao.PodeVotar)
            .Should().Be(("PRESIDENCIA", "FAVORAVEL", true));
        consulta.Votacao.Should().Be(new VotacaoNoJulgamentoDto(2, 2, 0, EncerraSozinha: false, Placar: null));
        consulta.MinhaParticipacao.PodeEncerrar.Should().BeTrue();
        Impedimentos(consulta).Should().BeEmpty();
        JsonSerializer.Serialize(consulta).Should().NotContain("DESFAVORAVEL");
    }

    [Fact(DisplayName = "Quem não votou não fica sabendo o sentido de voto algum enquanto a votação está aberta")]
    public async Task NaoVotou_NaoVeSentido()
    {
        _cenario.Propor();
        await _cenario.VotarAsync(_cenario.Integrante, "DESFAVORAVEL");
        _cenario.Atua(_cenario.Vice);

        JulgamentoDeRecursoParaABancaDto consulta = await ConsultarAsync();

        (consulta.MinhaParticipacao.Voto, consulta.MinhaParticipacao.PodeVotar).Should().Be((null, true));
        (consulta.Votacao!.VotosRegistrados, consulta.Votacao.Faltam, consulta.MinhaParticipacao.PodeEncerrar).Should().Be((1, 1, false));
        Impedimentos(consulta).Should().Equal(VotacaoDaBancaErrorCodes.FaltamVotos);
        JsonSerializer.Serialize(consulta).Should().NotContain("FAVORAVEL");
    }

    [Fact(DisplayName = "Encerrada a votação, traz o placar, e ninguém mais pode votar nem encerrar")]
    public async Task VotacaoEncerrada()
    {
        _cenario.Propor();
        await _cenario.VotarAsync(_cenario.Integrante, "FAVORAVEL");
        await _cenario.VotarAsync(_cenario.Presidencia, "FAVORAVEL");
        (await _cenario.EncerrarAsync()).IsSuccess.Should().BeTrue();

        JulgamentoDeRecursoParaABancaDto consulta = await ConsultarAsync();

        PlacarDoJulgamentoDto placar = consulta.Votacao!.Placar!;
        (placar.Sentido.Codigo, placar.Favoraveis, placar.Desfavoraveis).Should().Be(("FAVORAVEL", 2, 0));
        (consulta.MinhaParticipacao.PodeVotar, consulta.MinhaParticipacao.PodeEncerrar).Should().Be((false, false));
        Impedimentos(consulta).Should().Equal(JulgamentoDeRecursoErrorCodes.VotacaoEncerrada);
    }

    [Fact(DisplayName = "Depois de decidido, traz a decisão com a justificativa decifrada, sem dizer quem decidiu")]
    public async Task Decidido_TrazADecisaoSemAutor()
    {
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        _cenario.Escolher(motivo);
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        (await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).ValorEsperado();

        DecisaoDoRecursoDto decisao = (await ConsultarAsync()).DecisaoDoRecurso!;

        (decisao.Sentido.Codigo, decisao.Motivo, decisao.Justificativa, decisao.DecididaEm).Should().Be(("DESFAVORAVEL",
            new MotivoDaDecisaoDoRecursoDto(motivo.MotivoDeDecisaoOrigemId, "Motivo fictício"),
            CenarioDaBancaQueJulga.Justificativa, _cenario.Relogio.GetUtcNow()));
        Campos(JsonSerializer.SerializeToNode(decisao)).Should().BeEquivalentTo("Sentido", "Motivo", "Justificativa", "DecididaEm");
        decisao.ToString().Should().NotContain(CenarioDaBancaQueJulga.Justificativa);
    }

    [Fact(DisplayName = "A devolução mais recente vem com a justificativa decifrada, sem autor, mesmo com outra proposta registrada")]
    public async Task UltimaDevolucao_ContinuaDepoisDaNovaProposta()
    {
        _cenario.Propor();
        (await _cenario.DevolverAsync()).ValorEsperado();
        _cenario.Propor();

        DevolucaoDaPropostaNoJulgamentoDto devolucao = (await ConsultarAsync()).UltimaDevolucao!;

        devolucao.Should().Be(new DevolucaoDaPropostaNoJulgamentoDto(CenarioDaBancaQueJulga.Justificativa, _cenario.Relogio.GetUtcNow()));
        devolucao.ToString().Should().NotContain(CenarioDaBancaQueJulga.Justificativa);
    }

    [Theory(DisplayName = "A condução vem da permissão de presidir o julgamento, decidida sem registrar acesso")]
    [InlineData(ResultadoDoAcesso.Permitido, true)]
    [InlineData(ResultadoDoAcesso.Negado, false)]
    public async Task Conduz_PelaPermissao(ResultadoDoAcesso resultado, bool esperado)
    {
        _cenario.Permitir(resultado);

        ParticipacaoNoJulgamentoDto minha = (await ConsultarAsync()).MinhaParticipacao;

        (minha.Conduz, minha.ImpedimentosDoEncerramento is not null).Should().Be((esperado, esperado));
        await _cenario.Acesso.Received(1).PodeAsync(
            PermissaoSelecao.RecursosPresidirJulgamento.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        await _cenario.Acesso.DidNotReceive().AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Onde uma só pessoa decide, a consulta o diz, sem lugar com voto nem votação, e conduz quem está com o recurso")]
    public async Task UmaSoPessoaDecide_SemVotacao()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        cenario.Entregar(cenario.Presidencia);
        (await cenario.RegistrarPropostaAsync()).IsSuccess.Should().BeTrue();
        cenario.Acesso.ClearReceivedCalls();

        JulgamentoDeRecursoParaABancaDto consulta = (await cenario.ConsultarAsync()).ValorEsperado();

        (consulta.DecididoPorUmaPessoa, consulta.MinhaParticipacao.Funcao, consulta.MinhaParticipacao.PodeVotar, consulta.MinhaParticipacao.Conduz)
            .Should().Be((true, null, false, true));
        (consulta.Votacao, consulta.MinhaParticipacao.ImpedimentosDoEncerramento, consulta.MinhaParticipacao.PodeEncerrar)
            .Should().Be((null, null, false));
        await cenario.Acesso.Received(1).PodeAsync(
            PermissaoSelecao.RecursosJulgar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        cenario.Acesso.ReceivedCalls().Should().ContainSingle();
    }

    [Theory(DisplayName = "Quando a versão vigente e a que rege decidem de formas diferentes, só conduz quem tem as duas permissões")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FormasDiferentes_ConduzComAsDuasPermissoes(bool vigenteDeUmaSoPessoa)
    {
        CenarioDaBancaQueJulga cenario = vigenteDeUmaSoPessoa ? new() : CenarioDaBancaQueJulga.DeUmaSoPessoa();
        cenario.Ato = cenario.Ato with { UmaSoPessoaDecide = vigenteDeUmaSoPessoa };
        if (!vigenteDeUmaSoPessoa) { cenario.Entregar(cenario.Presidencia); }
        (await cenario.ConsultarAsync()).ValorEsperado().MinhaParticipacao.Conduz.Should().BeTrue();

        cenario.Negar(vigenteDeUmaSoPessoa ? PermissaoSelecao.RecursosPresidirJulgamento : PermissaoSelecao.RecursosJulgar);

        (await cenario.ConsultarAsync()).ValorEsperado().MinhaParticipacao.Conduz.Should().BeFalse();
    }

    [Fact(DisplayName = "Onde uma só pessoa decide, a consulta diz se o recurso está livre, com quem consulta ou com outra pessoa")]
    public async Task UmaSoPessoaDecide_ComQuemEstaORecurso()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        await ConferirAtribuicaoAsync(cenario, null, "LIVRE", conduz: false);

        AtribuicaoDoJulgamento atribuicao = cenario.Entregar(cenario.Integrante);

        await ConferirAtribuicaoAsync(cenario, atribuicao.Id, "COM_OUTRA_PESSOA", conduz: false);
        cenario.Atua(cenario.Integrante);
        await ConferirAtribuicaoAsync(cenario, atribuicao.Id, "COM_VOCE", conduz: true);
    }

    [Theory(DisplayName = "A consulta diz que se pode assumir o recurso livre só quando o edital deixa o avaliador escolher")]
    [InlineData("ESCOLHA_DO_AVALIADOR", true)]
    [InlineData("MANUAL", false)]
    [InlineData("AUTOMATICA", false)]
    public async Task UmaSoPessoaDecide_PodeAssumir(string forma, bool esperado)
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa(forma: forma);

        (await cenario.ConsultarAsync()).ValorEsperado().Atribuicao!.PodeAssumir.Should().Be(esperado);
    }

    [Fact(DisplayName = "Com o recurso já atribuído, a consulta não diz que se pode assumir, nem a quem está com ele")]
    public async Task UmaSoPessoaDecide_RecursoAtribuido_NaoSeAssume()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        cenario.Entregar(cenario.Integrante);

        (await cenario.ConsultarAsync()).ValorEsperado().Atribuicao!.PodeAssumir.Should().BeFalse();
        cenario.Atua(cenario.Integrante);
        (await cenario.ConsultarAsync()).ValorEsperado().Atribuicao!.PodeAssumir.Should().BeFalse();
    }

    [Fact(DisplayName = "Onde a banca vota, a consulta não informa atribuição")]
    public async Task BancaQueVota_SemAtribuicao() => (await ConsultarAsync()).Atribuicao.Should().BeNull();

    private static async Task ConferirAtribuicaoAsync(CenarioDaBancaQueJulga cenario, Guid? id, string situacao, bool conduz)
    {
        JulgamentoDeRecursoParaABancaDto consulta = (await cenario.ConsultarAsync()).ValorEsperado();
        (consulta.Atribuicao!.Id, consulta.Atribuicao.Situacao.Codigo, consulta.MinhaParticipacao.Conduz)
            .Should().Be((id, situacao, conduz));
    }

    [Fact(DisplayName = "Só vêm os motivos da versão que rege o julgamento que servem à decisão contestada")]
    public async Task MotivosAceitos()
    {
        MotivoDeDecisaoDoProcesso aceito = _cenario.Motivo(SentidoDoMotivo.Favoravel);
        _cenario.Escolher(aceito, _cenario.Motivo(SentidoDoMotivo.Favoravel, TipoMotivoDeDecisao.HomologacaoDasInscricoes),
            _cenario.Motivo(SentidoDoMotivo.Favoravel, lugar: LugarDaDecisao.DaFase(Guid.CreateVersion7())));

        MotivoAceitoNoJulgamentoDto motivo = (await ConsultarAsync()).MotivosAceitos.Should().ContainSingle().Subject;

        (motivo.Id, motivo.Nome, motivo.Sentido.Codigo).Should().Be((aceito.MotivoDeDecisaoOrigemId, "Motivo fictício", "FAVORAVEL"));
    }

    [Fact(DisplayName = "A banca cuja regra o sistema não sabe aplicar ainda consulta o julgamento, mas não vota")]
    public async Task RegraQueNaoSeAplica_Consulta()
    {
        CenarioDaBancaQueJulga cenario = new(RecursoContraAClassificacaoDoPsr.ComBancasDeRecurso(
            CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr), Guid.CreateVersion7()));
        cenario.Propor();

        JulgamentoDeRecursoParaABancaDto consulta = (await cenario.ConsultarAsync()).ValorEsperado();

        (consulta.MinhaParticipacao.Funcao, consulta.MinhaParticipacao.PodeVotar, consulta.Votacao).Should().Be((null, false, null));
    }

    [Fact(DisplayName = "O julgamento que não está com a banca não é encontrado, e nada mais é lido")]
    public async Task DeOutraBanca_NaoEncontrado()
    {
        (await _cenario.ConsultarAsync(Guid.CreateVersion7())).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado);

        _cenario.Motivos.ReceivedCalls().Should().BeEmpty();
        _cenario.Composicoes.ReceivedCalls().Should().BeEmpty();
        _cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A resposta não tem campo de quem recorreu, de quem votou, do texto do recurso nem de documento, nem vazio")]
    public async Task Resposta_SoOsCamposPrevistos()
    {
        _cenario.Propor();
        await _cenario.VotarAsync(_cenario.Presidencia, "FAVORAVEL");

        JsonObject resposta = JsonSerializer.SerializeToNode(await ConsultarAsync())!.AsObject();

        Campos(resposta).Should().BeEquivalentTo(
            "Id", "Decisao", "EncaminhadoEm", "FimDoPrazoDeRecurso", "Situacao", "Proposta", "MinhaParticipacao", "Votacao",
            "DecididoPorUmaPessoa", "MotivosAceitos", "Atribuicao", "DecisaoDoRecurso", "UltimaDevolucao");
        Campos(resposta["Proposta"]).Should().BeEquivalentTo("Id", "Numero", "RegistradaEm", "Melhora");
        Campos(resposta["MinhaParticipacao"]).Should().BeEquivalentTo(
            "Funcao", "Voto", "PodeVotar", "Conduz", "PodeEncerrar", "ImpedimentosDoEncerramento");
        Campos(resposta["Votacao"]).Should().BeEquivalentTo(
            "VotosNecessarios", "VotosRegistrados", "Faltam", "EncerraSozinha", "Placar");
        resposta.ToJsonString().Should().NotContain(_cenario.Julgamento.InscricaoId.ToString()).And.NotContain("conta-de-teste");
    }

    private static IEnumerable<string> Campos(JsonNode? objeto) => objeto!.AsObject().Select(static campo => campo.Key);

    private static IEnumerable<string> Impedimentos(JulgamentoDeRecursoParaABancaDto consulta) =>
        consulta.MinhaParticipacao.ImpedimentosDoEncerramento!.Select(static impedimento => impedimento.Codigo);

    private async Task<JulgamentoDeRecursoParaABancaDto> ConsultarAsync() => (await _cenario.ConsultarAsync()).ValorEsperado();
}
