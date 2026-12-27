namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Recursos;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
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
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A consulta de um julgamento mostra o número, o nome e a análise contestada de quem recorreu, registra o acesso à inscrição
/// antes de decifrar, e mostra a quem consulta a própria participação e só a quantidade dos votos dos outros.
/// </summary>
public sealed class ObterJulgamentoDeRecursoDaBancaQueryHandlerTests
{
    private readonly CenarioDaBancaQueJulga _cenario = new();

    [Theory(DisplayName = "A consulta mostra o desempate declarado para a votação do recurso")]
    [InlineData("VOTO_DA_PRESIDENCIA", "MAIORIA_SIMPLES", null, "Voto da presidência")]
    [InlineData("NOVA_VOTACAO", "MAIORIA_SIMPLES", null, "Nova votação")]
    [InlineData(null, "UNANIMIDADE", "DESFAVORAVEL", null)]
    public async Task Votacao_DesempateDoEdital(string? desempate, string criterio, string? semUnanimidade, string? rotulo)
    {
        JsonObject edital = JsonNode.Parse(CenarioDaBancaQueJulga.EditalComABanca())!.AsObject();
        JsonNode regra = edital["cronogramaFases"]!["fases"]!.AsArray().SelectMany(static fase => fase!["bancasRequeridas"]?.AsArray() ?? [])
            .Single(static banca => banca!["id"]!.GetValue<string>() == CenarioDaBancaQueJulga.BancaId.ToString())!["regraDeDeliberacao"]!;
        regra["desempate"] = desempate;
        regra["criterio"] = criterio;
        regra["semUnanimidade"] = semUnanimidade;
        CenarioDaBancaQueJulga cenario = new(PerfilCanonicoV1.Instancia.Serializar(edital));
        cenario.Propor();

        CodigoComRotulo<DesempateDaVotacao>? resultado = (await cenario.ConsultarAsync()).ValorEsperado().Votacao!.Desempate;

        (resultado?.Codigo, resultado?.Rotulo).Should().Be((desempate, rotulo));
    }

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
        consulta.Votacao.Should().BeEquivalentTo(new { VotosNecessarios = 2, VotosRegistrados = 2, Faltam = 0, EncerraSozinha = false, Placar = (PlacarDoJulgamentoDto?)null });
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

    [Fact(DisplayName = "A decisão desfavorável com itens do edital os traz na consulta, na ordem informada")]
    public async Task Decidido_TrazOsItensDoEdital()
    {
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        _cenario.Escolher(motivo);
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        (await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId, itens: ["9.2.1", "3.8"])).ValorEsperado();

        DecisaoDoRecursoDto decisao = (await ConsultarAsync()).DecisaoDoRecurso!;

        decisao.ItensDoEdital.Should().Equal("9.2.1", "3.8");
    }

    [Fact(DisplayName = "A decisão favorável vem sem o campo dos itens do edital")]
    public async Task DecididoFavoravel_SemOCampoDosItens()
    {
        CenarioDaBancaQueJulga cenario = new(tipo: TipoMotivoDeDecisao.AnaliseDocumental);
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(SentidoDoMotivo.Favoravel);
        cenario.Escolher(motivo);
        await cenario.VotarPropostaAsync(SentidoDoMotivo.Favoravel);
        (await cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).ValorEsperado();

        DecisaoDoRecursoDto decisao = (await cenario.ConsultarAsync()).ValorEsperado().DecisaoDoRecurso!;

        Campos(JsonSerializer.SerializeToNode(decisao)).Should().NotContain("ItensDoEdital");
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
        _cenario.Acesso.PodeAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(resultado);

        ParticipacaoNoJulgamentoDto minha = (await ConsultarAsync()).MinhaParticipacao;

        (minha.Conduz, minha.ImpedimentosDoEncerramento is not null).Should().Be((esperado, esperado));
        await _cenario.Acesso.Received(1).PodeAsync(
            PermissaoSelecao.RecursosPresidirJulgamento.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        await _cenario.Acesso.DidNotReceive().AvaliarAsync(
            PermissaoSelecao.RecursosPresidirJulgamento.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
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
        await cenario.Acesso.DidNotReceive().PodeAsync(PermissaoSelecao.RecursosPresidirJulgamento.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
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

        NegarSoNaConducao(cenario, vigenteDeUmaSoPessoa ? PermissaoSelecao.RecursosPresidirJulgamento : PermissaoSelecao.RecursosJulgar);

        (await cenario.ConsultarAsync()).ValorEsperado().MinhaParticipacao.Conduz.Should().BeFalse();
    }

    // Sem a permissão de julgar a consulta nem sai; aqui só a conferência da condução deixa de a ter.
    private static void NegarSoNaConducao(CenarioDaBancaQueJulga cenario, PermissaoSelecao permissao) =>
        cenario.Acesso.PodeAsync(permissao.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(ResultadoDoAcesso.Negado);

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

    [Fact]
    public async Task Atribuicao_PessoaSubstituida_AguardaNovaAtribuicao()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        AtribuicaoDoJulgamento atribuicao = cenario.Entregar(cenario.Integrante);
        DesignacaoNaBanca suplente = cenario.Banca.Suplente("suplente");
        cenario.Banca.Substituir(cenario.Integrante, suplente, 1, 3);

        await ConferirAtribuicaoAsync(cenario, atribuicao.Id, "AGUARDA_NOVA_ATRIBUICAO", conduz: false);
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

    [Fact(DisplayName = "No recurso contra a falta de envio só vêm os motivos favoráveis: negar não pede motivo")]
    public async Task MotivosDaFaltaDeEnvio()
    {
        MotivoDeDecisaoDoProcesso favoravel = _cenario.Motivo(SentidoDoMotivo.Favoravel);
        _cenario.Escolher(favoravel, _cenario.Motivo(SentidoDoMotivo.Desfavoravel));
        _cenario.Origem.ContestaFaltaDeEnvioAsync(default!, default).ReturnsForAnyArgs(Result<bool>.Success(true));

        MotivoAceitoNoJulgamentoDto motivo = (await ConsultarAsync()).MotivosAceitos.Should().ContainSingle().Subject;

        motivo.Id.Should().Be(favoravel.MotivoDeDecisaoOrigemId);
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
        await NadaFoiLidoDaPessoaAsync(_cenario);
    }

    [Fact(DisplayName = "Traz o número da inscrição, o nome de exibição e a análise contestada pelo nome que o edital dá à fase")]
    public async Task QuemRecorreu_EAnaliseContestada()
    {
        JulgamentoDeRecursoParaABancaDto consulta = await ConsultarAsync();

        (consulta.NumeroInscricao, consulta.Nome).Should().Be(
            (CenarioDaBancaQueJulga.NumeroDe(_cenario.Julgamento.InscricaoId), CenarioDaBancaQueJulga.NomeDeQuemRecorre));
        consulta.AnaliseContestada.Should().Be(new AnaliseContestadaDto(NomeDaFaseContestada(_cenario), Chamada: null));
        Campos(JsonSerializer.SerializeToNode(consulta.AnaliseContestada)).Should().Equal("Nome");
        consulta.ToString().Should().NotContain(consulta.Nome!).And.NotContain(consulta.NumeroInscricao);
    }

    [Fact(DisplayName = "No recurso de uma chamada, a análise é a etapa contestada, com o identificador e o número da chamada")]
    public async Task DeUmaChamada_TrazAChamada()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada(impede: false);

        AnaliseContestadaDto analise = (await cenario.ConsultarAsync()).ValorEsperado().AnaliseContestada;

        analise.Nome.Should().NotBeNullOrWhiteSpace();
        analise.Chamada.Should().Be(new ChamadaDaAnaliseContestadaDto(cenario.Julgamento.ChamadaId!.Value, CenarioDaBancaQueJulga.NumeroDaChamada));
    }

    [Fact(DisplayName = "A inscrição sem nome vem só com o número, sem o campo do nome")]
    public async Task SemNome_SemOCampo()
    {
        _cenario.Identificacao.LerNomesAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string>());

        JulgamentoDeRecursoParaABancaDto consulta = await ConsultarAsync();

        Campos(JsonSerializer.SerializeToNode(consulta)).Should().Contain("NumeroInscricao").And.NotContain("Nome");
    }

    [Fact(DisplayName = "A inscrição é registrada antes de o julgamento ser decifrado e de o nome e a justificativa serem lidos")]
    public async Task Registro_AntesDeDecifrar()
    {
        await DecidirORecursoAsync();
        _cenario.Julgamentos.ClearReceivedCalls();

        await ConsultarAsync();

        Guid[] inscricao = [_cenario.Julgamento.InscricaoId];
        Received.InOrder(() =>
        {
            _ = _cenario.Acesso.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(inscricao)), resourceEhInscricao: true, Arg.Any<CancellationToken>());
            _ = _cenario.Julgamentos.ObterAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
            _ = _cenario.Identificacao.LerNomesAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _cenario.Cifrador.DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Sem conseguir registrar o acesso, a consulta falha sem decifrar nem ler dado da pessoa")]
    public async Task RegistroFalha_NadaEhLido()
    {
        _cenario.Acesso.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("falha de teste"))));

        await _cenario.Invoking(static cenario => cenario.ConsultarAsync()).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        await _cenario.Julgamentos.DidNotReceive().ObterAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _cenario.Identificacao.DidNotReceive().LerNomesAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        _cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem a permissão de julgar, o julgamento nem é procurado")]
    public async Task SemPermissao_NadaEhLido()
    {
        _cenario.Negar(PermissaoSelecao.RecursosJulgar);

        (await _cenario.ConsultarAsync()).IsFailure.Should().BeTrue();

        _cenario.Julgamentos.ReceivedCalls().Should().BeEmpty();
        await NadaFoiLidoDaPessoaAsync(_cenario);
    }

    [Fact(DisplayName = "A banca de quem avaliou não encontra o julgamento, e nada é registrado nem lido")]
    public async Task BancaImpedida_NadaEhLido()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.Avaliaram(cenario.Vice.Pessoa);

        (await cenario.ConsultarAsync()).IsFailure.Should().BeTrue();

        await cenario.Julgamentos.DidNotReceive().ObterAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await NadaFoiLidoDaPessoaAsync(cenario);
    }

    [Fact(DisplayName = "A resposta traz de quem recorreu só o número e o nome, e não tem campo de quem votou, do texto nem de documento")]
    public async Task Resposta_SoOsCamposPrevistos()
    {
        _cenario.Propor();
        await _cenario.VotarAsync(_cenario.Presidencia, "FAVORAVEL");

        JsonObject resposta = JsonSerializer.SerializeToNode(await ConsultarAsync())!.AsObject();

        Campos(resposta).Should().BeEquivalentTo(
            "Id", "NumeroInscricao", "Nome", "AnaliseContestada", "Decisao", "EncaminhadoEm", "FimDoPrazoDeRecurso", "Situacao", "Proposta", "MinhaParticipacao", "Votacao",
            "DecididoPorUmaPessoa", "MotivosAceitos", "Atribuicao", "DecisaoDoRecurso", "UltimaDevolucao");
        Campos(resposta["Proposta"]).Should().BeEquivalentTo("Id", "Numero", "RegistradaEm", "Melhora", "Notas");
        Campos(resposta["MinhaParticipacao"]).Should().BeEquivalentTo(
            "Funcao", "Voto", "PodeVotar", "Conduz", "PodeEncerrar", "ImpedimentosDoEncerramento");
        Campos(resposta["Votacao"]).Should().BeEquivalentTo(
            "VotosNecessarios", "VotosRegistrados", "Faltam", "EncerraSozinha", "Placar", "Desempate");
        resposta.ToJsonString().Should().NotContain(_cenario.Julgamento.InscricaoId.ToString()).And.NotContain("conta-de-teste");
    }

    private static IEnumerable<string> Campos(JsonNode? objeto) => objeto!.AsObject().Select(static campo => campo.Key);

    private static IEnumerable<string> Impedimentos(JulgamentoDeRecursoParaABancaDto consulta) =>
        consulta.MinhaParticipacao.ImpedimentosDoEncerramento!.Select(static impedimento => impedimento.Codigo);

    private async Task<JulgamentoDeRecursoParaABancaDto> ConsultarAsync() => (await _cenario.ConsultarAsync()).ValorEsperado();

    private async Task DecidirORecursoAsync()
    {
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        _cenario.Escolher(motivo);
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        (await _cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).ValorEsperado();
    }

    private static string NomeDaFaseContestada(CenarioDaBancaQueJulga cenario) =>
        new EnvelopeCodec().Reidratar(cenario.VersaoRegente).ValorEsperado().Configuracao.Cronograma.CronogramaFases
            .First(fase => fase.TipoFaseOrigemId == cenario.Julgamento.Contestada.Lugar.TipoFaseOrigemId).Citacao.Nome;

    private static async Task NadaFoiLidoDaPessoaAsync(CenarioDaBancaQueJulga cenario)
    {
        await cenario.Acesso.DidNotReceive().RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        cenario.Numeros.ReceivedCalls().Should().BeEmpty();
        cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
        cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
    }
}
