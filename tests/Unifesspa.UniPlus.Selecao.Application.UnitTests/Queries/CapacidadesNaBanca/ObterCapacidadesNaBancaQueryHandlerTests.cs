namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CapacidadesNaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CapacidadesNaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>
/// A consulta de capacidades pergunta, sem registrar acesso, se a pessoa pode cada ato do INEP em ao menos uma banca do
/// processo, no mesmo recurso da banca que o ato usa. Sem banca elegível, sem concessão ou sem designação a capacidade é falsa,
/// e só o processo que não existe é recusado.
/// </summary>
public sealed class ObterCapacidadesNaBancaQueryHandlerTests : CapacidadesNaBancaTestsBase
{
    private const string Fase = "HOMOLOGACAO";

    private static FaseCronograma FaseComUmaBanca(string chave, int ordem = 1) =>
        FaseQueConfirmaOInep(Fase + ordem, ordem, 2026, [BancaDeHomologacao(chave), BancaDeImportacao(chave + "_inep")]);

    [Fact(DisplayName = "a permissão e a designação à banca permitem resolver conflito sem alterar as demais capacidades")]
    public async Task ResolverConflito_ComPermissaoEDesignacao_PermiteResolver()
    {
        FaseCronograma fase = FaseComUmaBanca("homologacao");
        Vigente(fase);
        Permitir(PermissaoSelecao.NotasEnemResolverConflito, fase.BancasRequeridas.Last().Id);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value.Should().BeEquivalentTo(new CapacidadesNaBancaDto(false, false, false, false, true, false, [], [], false, [], []) { BancasComSessoes = [] });
    }

    [Fact(DisplayName = "a permissão negada impede resolver conflito")]
    public async Task ResolverConflito_SemPermissao_NaoPermiteResolver()
    {
        Vigente(FaseComUmaBanca("homologacao"));
        Responder(ResultadoDoAcesso.Negado);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.ResolverConflitoDoInep.Should().BeFalse();
    }

    [Fact(DisplayName = "a permissão concedida sem banca de importação não permite resolver conflito")]
    public async Task ResolverConflito_SemBancaDeImportacao_NaoPermiteResolver()
    {
        Vigente(FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")]));
        Permitir(PermissaoSelecao.NotasEnemResolverConflito);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.ResolverConflitoDoInep.Should().BeFalse();
    }

    [Fact(DisplayName = "a presidência concedida liga só gerar e importar; consultar e decidir ficam falsos")]
    public async Task Presidencia_LigaGerarEImportar()
    {
        Vigente(FaseComUmaBanca("homologacao"));
        Permitir(PermissaoSelecao.EnviosInepGerar);
        Permitir(PermissaoSelecao.NotasEnemImportar);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value.Should().BeEquivalentTo(new CapacidadesNaBancaDto(true, true, false, false, false, false, [], [], false, [], []) { BancasComSessoes = [] }, opcoes => opcoes.Excluding(x => x.BancasDeHomologacao));
    }

    [Fact(DisplayName = "a designação à banca liga a consulta do retorno e a dos envios, e não gerar nem importar")]
    public async Task Designacao_LigaAsConsultas()
    {
        Vigente(FaseComUmaBanca("homologacao"));
        Permitir(PermissaoSelecao.LotesDoRetornoDoInepConsultar);
        Permitir(PermissaoSelecao.EnviosDoInepConsultar);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value.Should().BeEquivalentTo(new CapacidadesNaBancaDto(false, false, true, true, false, false, [], [], false, [], []) { BancasComSessoes = [] }, opcoes => opcoes.Excluding(x => x.BancasDeHomologacao));
    }

    [Fact(DisplayName = "emitir o parecer sobre a inscrição na homologação vem verdadeiro quando a permissão é concedida")]
    public async Task DecidirHomologacao_ComPermissao_ResultadoVerdadeiro()
    {
        Vigente(FaseComUmaBanca("homologacao"));
        Responder(ResultadoDoAcesso.Permitido);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value.Should().BeEquivalentTo(new CapacidadesNaBancaDto(true, true, true, true, true, true, [], [], false, [], []) { BancasComSessoes = [] }, opcoes => opcoes.Excluding(x => x.BancasDeHomologacao));
    }

    [Fact(DisplayName = "basta uma banca elegível: a permissão concedida só na segunda banca liga a capacidade")]
    public async Task UmaBancaElegivelBasta()
    {
        FaseCronograma primeira = FaseComUmaBanca("homologacao_a", 1);
        FaseCronograma segunda = FaseComUmaBanca("homologacao_b", 2);
        Vigente(primeira, segunda);
        Guid bancaDaSegunda = segunda.BancasRequeridas.Last().Id;
        Permitir(PermissaoSelecao.EnviosInepGerar, bancaDaSegunda);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.GerarEnvioAoInep.Should().BeTrue();
        resultado.Value.ImportarRetornoDoInep.Should().BeFalse();
    }

    [Fact]
    public async Task Consultar_BancasPermitidas_RetornaEmOrdemDaFase()
    {
        FaseCronograma primeira = FaseComUmaBanca("homologacao_a", 1);
        FaseCronograma segunda = FaseComUmaBanca("homologacao_b", 2);
        Vigente(segunda, primeira);
        Permitir(PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.DecidirHomologacao.Should().BeTrue();
        resultado.Value.BancasDeHomologacao.Select(b => b.FaseId).Should().Equal(primeira.Id, segunda.Id);
        resultado.Value.BancasDeHomologacao.Select(b => b.BancaId).Should().Equal(
            primeira.BancasRequeridas.First().Id, segunda.BancasRequeridas.First().Id);
        resultado.Value.BancasDeHomologacao.Should().OnlyContain(b => !string.IsNullOrWhiteSpace(b.Nome));
    }

    [Fact]
    public async Task Consultar_BancaNegada_RetornaSomentePermitida()
    {
        FaseCronograma primeira = FaseComUmaBanca("homologacao_a", 1);
        FaseCronograma segunda = FaseComUmaBanca("homologacao_b", 2);
        Vigente(primeira, segunda);
        Permitir(PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao, segunda.BancasRequeridas.First().Id);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.BancasDeHomologacao.Should().ContainSingle().Which.BancaId.Should().Be(segunda.BancasRequeridas.First().Id);
        resultado.Value.DecidirHomologacao.Should().BeTrue();
    }

    [Fact]
    public async Task Consultar_PessoaQueAvaliaNumaBancaDeEtapa_TrazABancaSemLigarAsOutrasCapacidades()
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar();
        Publicar(BancaQueAvaliaCadastrosDeTeste.Configuracao(banca));
        IVerificadorDeAcesso acesso = new DecisoesDeAcessoDeTeste("avaliadora", PermissaoSelecao.AvaliacoesAvaliar).DesignadaA(banca.Id).Verificador;
        PessoaDaBanca pessoa = new("emissor-de-teste", "avaliadora");
        _usuario.Issuer.Returns(pessoa.Emissor);
        _usuario.UserId.Returns(pessoa.ContaId);
        _designacoes.ObterEmExercicioAsync(banca.Id, pessoa, DivulgacaoDeTeste.DentroDoPeriodo, Arg.Any<CancellationToken>()).Returns(
            DesignacaoNaBanca.Criar(banca.Id, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, DivulgacaoDeTeste.InicioDoPeriodo));

        CapacidadesNaBancaDto capacidades = (await ConsultarAsync(acesso)).Value!;

        capacidades.BancasDeAvaliacao.Should().ContainSingle().Which.BancaId.Should().Be(banca.Id);
        capacidades.Should().BeEquivalentTo(new CapacidadesNaBancaDto(false, false, false, false, false, false, [], [], false, [], []) { BancasComSessoes = [] },
            opcoes => opcoes.Excluding(x => x.BancasDeAvaliacao));
    }

    [Fact(DisplayName = "a pergunta usa o recurso da banca na unidade da fase, com a classe de proteção que cada permissão declara")]
    public async Task Pergunta_UsaORecursoDaBancaComAClasseDaPermissao()
    {
        FaseCronograma fase = FaseComUmaBanca("homologacao");
        Vigente(fase);

        await ConsultarAsync();

        await ConferirPerguntaAsync(PermissaoSelecao.EnviosInepGerar, ClassificacaoDeProtecao.Identificador, fase);
        await ConferirPerguntaAsync(PermissaoSelecao.LotesDoRetornoDoInepConsultar, ClassificacaoDeProtecao.Pessoal, fase);
    }

    private async Task ConferirPerguntaAsync(PermissaoSelecao permissao, ClassificacaoDeProtecao classe, FaseCronograma fase)
    {
        string codigo = permissao.Codigo;
        await _verificador.Received(1).PodeAsync(
            Arg.Is<PermissionRequirement>(requisito => requisito.Permissao == codigo),
            Arg.Is<ResourceContext?>(recurso => recurso!.Sensibilidade == classe && DaBancaDaFase(recurso, fase)),
            Arg.Any<CancellationToken>());
    }

    private bool DaBancaDaFase(ResourceContext recurso, FaseCronograma fase) =>
        recurso.ProcessoId == _processoId && recurso.UnidadeProprietariaId == UnidadesDeTeste.Ceps.OrigemId
        && recurso.Banca!.FaseId == fase.Id && recurso.Banca.BancaId == fase.BancasRequeridas.Last().Id;

    [Fact(DisplayName = "a consulta de capacidade não pede nem registra decisão de acesso")]
    public async Task NaoRegistraAcesso()
    {
        Vigente(FaseComUmaBanca("homologacao"));
        Responder(ResultadoDoAcesso.Permitido);

        await ConsultarAsync();

        await _verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Theory(DisplayName = "o impedimento e o aceite pendente do termo deixam a capacidade falsa, sem erro")]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente)]
    public async Task RecusasDoAcesso_DeixamFalso(ResultadoDoAcesso recusa)
    {
        Vigente(FaseComUmaBanca("homologacao"));
        Responder(recusa);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.BancasDeHomologacao.Should().BeEmpty();
        resultado.Value.Should().BeEquivalentTo(new CapacidadesNaBancaDto(false, false, false, false, false, false, [], [], false, [], []) { BancasComSessoes = [] }, opcoes => opcoes.Excluding(x => x.BancasDeHomologacao));
    }

    [Fact(DisplayName = "a identidade incompleta recusa a consulta, como em qualquer decisão de acesso")]
    public async Task IdentidadeIncompleta_Recusa()
    {
        Vigente(FaseComUmaBanca("homologacao"));
        Responder(ResultadoDoAcesso.IdentidadeIncompleta);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.IdentidadeIncompleta);
    }

    [Fact]
    public async Task IdentidadeIncompleta_NaHomologacao_RecusaConsulta()
    {
        Vigente(FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao_a"), BancaDeHomologacao("homologacao_b")]));
        Responder(ResultadoDoAcesso.IdentidadeIncompleta);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.IdentidadeIncompleta);
    }

    [Fact(DisplayName = "a fase com mais de uma banca não tem contexto para os atos do INEP, mas permite emitir o parecer sobre a inscrição na homologação")]
    public async Task MaisDeUmaBanca_ComPermissao_PermiteDecidirHomologacao()
    {
        Vigente(FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao_a"), BancaDeHomologacao("homologacao_b")]));
        Responder(ResultadoDoAcesso.Permitido);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value.Should().BeEquivalentTo(new CapacidadesNaBancaDto(false, false, false, false, false, true, [], [], false, [], []) { BancasComSessoes = [] }, opcoes => opcoes.Excluding(x => x.BancasDeHomologacao));
        string permissao = PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Requisito.Permissao;
        await _verificador.Received().PodeAsync(
            Arg.Is<PermissionRequirement>(requisito => requisito.Permissao == permissao),
            Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        await _verificador.DidNotReceive().PodeAsync(
            Arg.Is<PermissionRequirement>(requisito => requisito.Permissao != permissao),
            Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "a fase com mais de uma banca e sem permissão não permite emitir o parecer sobre a inscrição na homologação")]
    public async Task MaisDeUmaBanca_SemPermissao_NaoPermiteDecidirHomologacao()
    {
        Vigente(FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao_a"), BancaDeHomologacao("homologacao_b")]));
        Responder(ResultadoDoAcesso.Negado);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value.Should().BeEquivalentTo(new CapacidadesNaBancaDto(false, false, false, false, false, false, [], [], false, [], []) { BancasComSessoes = [] }, opcoes => opcoes.Excluding(x => x.BancasDeHomologacao));
    }

    [Fact(DisplayName = "o processo sem versão vigente responde tudo falso, sem perguntar ao acesso")]
    public async Task SemVersaoVigente_TudoFalso()
    {
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(true);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value.Should().BeEquivalentTo(new CapacidadesNaBancaDto(false, false, false, false, false, false, [], [], false, [], []) { BancasComSessoes = [] }, opcoes => opcoes.Excluding(x => x.BancasDeHomologacao));
        await _verificador.DidNotReceiveWithAnyArgs().PodeAsync(default!, default, default);
    }

    private (FaseCronograma Fase, Guid BancaDeRecursos) VigenteComRecurso()
    {
        FaseCronograma fase = HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(1);
        Vigente(fase);
        return (fase, fase.BancasRequeridas.Single(static banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos).Id);
    }

    [Fact(DisplayName = "lista só a banca que julga o recurso, sem presidir, quando apenas julgar é concedido")]
    public async Task Recurso_SoJulgar_ListaSemPresidir()
    {
        (FaseCronograma fase, Guid banca) = VigenteComRecurso();
        Permitir(PermissaoSelecao.RecursosJulgar);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        BancaDeRecursoDto listada = resultado.Value!.BancasDeRecurso.Should().ContainSingle().Subject;
        listada.Should().BeEquivalentTo(new { FaseId = fase.Id, BancaId = banca, PodePresidir = false, DecididoPorUmaPessoa = false });
        listada.Nome.Should().NotBeNullOrWhiteSpace();
    }

    [Fact(DisplayName = "a banca de recurso que não vota vem marcada como de decisão por uma só pessoa")]
    public async Task Recurso_BancaSemVotacao_MarcaDecisaoPorUmaPessoa()
    {
        RegraDeDeliberacao semVotacao = RegraDeDeliberacao.Criar(
            new DeclaracaoDaDeliberacao("ATO_INDIVIDUAL", 1, 0, new(null, null, null, null, null))).Value!;
        Vigente(HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(1, bancas:
        [
            BancasDeTeste.DaHomologacaoDasInscricoesDaFase(), BancasDeTeste.DaFase(TipoDeBanca.ImportacaoDeCandidatos),
            BancasDeTeste.DeRecursosDaFase(semVotacao),
        ]));
        Permitir(PermissaoSelecao.RecursosJulgar);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.BancasDeRecurso.Should().ContainSingle().Which.DecididoPorUmaPessoa.Should().BeTrue();
    }

    [Fact(DisplayName = "a banca vem com a presidência quando julgar e presidir são concedidos nela")]
    public async Task Recurso_JulgarEPresidir_PodePresidir()
    {
        (_, Guid banca) = VigenteComRecurso();
        Permitir(PermissaoSelecao.RecursosJulgar, banca);
        Permitir(PermissaoSelecao.RecursosPresidirJulgamento, banca);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.BancasDeRecurso.Should().ContainSingle().Which.PodePresidir.Should().BeTrue();
    }

    [Fact(DisplayName = "presidir sem julgar não lista a banca")]
    public async Task Recurso_SoPresidir_NaoLista()
    {
        VigenteComRecurso();
        Permitir(PermissaoSelecao.RecursosPresidirJulgamento);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.BancasDeRecurso.Should().BeEmpty();
    }

    [Theory(DisplayName = "a identidade incompleta em qualquer das duas perguntas do recurso recusa a consulta")]
    [InlineData(PermissaoSelecao.RecursosJulgar)]
    [InlineData(PermissaoSelecao.RecursosPresidirJulgamento)]
    public async Task Recurso_IdentidadeIncompleta_Recusa(PermissaoSelecao incompleta)
    {
        VigenteComRecurso();
        Permitir(PermissaoSelecao.RecursosJulgar);
        string codigo = incompleta.Codigo;
        _verificador
            .PodeAsync(Arg.Is<PermissionRequirement>(requisito => requisito.Permissao == codigo), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(ResultadoDoAcesso.IdentidadeIncompleta);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.IdentidadeIncompleta);
    }

    [Fact(DisplayName = "a retificação no meio do julgamento inclui a banca dedicada e mantém a avaliadora que tem recurso pendente")]
    public async Task Recurso_RetificacaoNoMeioDoJulgamento_ListaAsDuas()
    {
        (BancaRequerida avaliadora, BancaRequerida dedicada) = (BancasDeTeste.DaHomologacaoDasInscricoesDaFase(), BancasDeTeste.DeRecursosDaFase());
        FaseCronograma fase = FaseComRecurso([avaliadora], UnidadesDeTeste.Ceps);
        Vigente(fase);
        Permitir(PermissaoSelecao.RecursosJulgar);
        (await ConsultarAsync()).Value!.BancasDeRecurso.Select(static banca => banca.BancaId).Should().Equal(avaliadora.Id);

        fase.IncluirBancas([dedicada]);
        Vigente(fase);
        ComRecursoPendente(avaliadora.Id);
        IReadOnlyList<BancaDeRecursoDto> bancas = (await ConsultarAsync()).Value!.BancasDeRecurso;

        bancas.Select(static banca => (banca.FaseId, banca.BancaId)).Should().BeEquivalentTo([(fase.Id, avaliadora.Id), (fase.Id, dedicada.Id)]);
        bancas.Select(static banca => banca.Nome).Should().OnlyHaveUniqueItems().And.NotContain(string.Empty);
    }

    [Fact(DisplayName = "o processo que não existe é recusado como não encontrado")]
    public async Task ProcessoInexistente_NaoEncontrado()
    {
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(false);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
    }
}
