namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;


using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

/// <summary>
/// Cobertura do <see cref="DefinirDadosColetadosCommandHandler"/>: a coletabilidade (só dado declarado com binding de campo
/// de inscrição), a validação semântica das pré-condições contra o vocabulário fechado e a obrigatoriedade dos itens.
/// Os casos usam o formulário de habilitação, livre da seção reservada do conjunto básico, que a inscrição monta e confere à parte.
/// </summary>
public sealed class DefinirDadosColetadosCommandHandlerTests
{
    private static (ProcessoSeletivo Processo, DadoColetado BaixaRenda) ProcessoComInscricaoGravadaSemOsTresDados(int ordemDaBaixaRenda, int ordemDoGrupo)
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        processo.DefinirItensComFaseDeInscricao([]).IsSuccess.Should().BeTrue();
        DadoColetado baixaRenda = BaixaRendaNaSecao(ordemDaBaixaRenda);
        processo.DefinirDadosColetados(
                PapelDoFormularioDeTeste.Inscricao, [.. FormularioDeTeste.DadosBasicosDeAntesDosDadosDeGenero(), baixaRenda], [ComposicaoFamiliar(ordemDoGrupo)])
            .IsSuccess.Should().BeTrue();
        processo.DadosColetados.Where(static f => f.DadoCodigo is "SEXO_CIVIL" or "IDENTIDADE_GENERO" or "ORIENTACAO_SEXUAL")
            .Should().BeEmpty("pré-condição: o formulário foi gravado antes dos três dados");

        return (processo, baixaRenda);
    }

    private static DadoColetado BaixaRendaNaSecao(int ordem) => DadoColetadoDeTeste.Coletando("BAIXA_RENDA", ordem)
        .ComRotulo("Baixa renda")
        .NaSecao(FormularioDeTeste.Secao)
        .Construir();

    private static GrupoColetado ComposicaoFamiliar(int ordem) => GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", ordem)
            .ComOcorrencias(0, 10)
            .ComCampos(DadoColetadoDeTeste.Coletando("PARENTESCO_MEMBRO_FAMILIA", 0)
                .ComRotulo("Parentesco")
                .DoTipo(TipoDeCampo.EscolhaUnica)
                .ComObrigatoriedade(Obrigatoriedade.Sempre)
                .Construir())
            .Construir();

    private static Task<Result> RegravarSoOsItensAsync(ProcessoSeletivo processo, DadoColetado baixaRenda) =>
        DefinirNaInscricaoAsync(
            NovosMocks(processo, processo.Id), processo,
            [EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", baixaRenda.Ordem).ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").NaSecao(FormularioDeTeste.Secao).Construir()]);

    [Fact(DisplayName = "O formulário de inscrição gravado antes dos dados de sexo e gênero recebe os três na gravação, sem colidir com a ordem dos itens")]
    public async Task Handle_InscricaoGravadaSemOsTresDados_ReporOsItensSemColidirAOrdem()
    {
        (ProcessoSeletivo processo, DadoColetado baixaRenda) = ProcessoComInscricaoGravadaSemOsTresDados(
            ConjuntoBasicoDaInscricao.Itens.Count - 3, ConjuntoBasicoDaInscricao.Itens.Count - 2);
        CodigosDaConferencia(processo).Should().Contain(FormularioProcessoErrorCodes.InscricaoSemConjuntoBasico);

        Result resultado = await RegravarSoOsItensAsync(processo, baixaRenda);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        List<DadoColetado> daInscricao = [.. processo.DadosColetados.Where(f => f.FormularioId == processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Id)];
        daInscricao.Select(static f => f.DadoCodigo).Should().Contain(ConjuntoBasicoDaInscricao.Dados);
        CodigosDaConferencia(processo).Should().NotContain(FormularioProcessoErrorCodes.InscricaoSemConjuntoBasico, "a regravação repõe o conjunto básico");
        daInscricao.Select(static f => f.Ordem).Concat(processo.GruposColetados.Select(static g => g.Ordem)).Should().OnlyHaveUniqueItems();
        processo.GruposColetados.Single().Ordem.Should().Be(baixaRenda.Ordem + 1 + 3, "o grupo omitido sobe com os itens, para a ordem seguir única");
        daInscricao.Where(static f => ConjuntoBasicoDaInscricao.Dados.Contains(f.DadoCodigo))
            .Should().OnlyContain(static f => f.PaginaCodigo == ConjuntoBasicoDaInscricao.CodigoDaSecao);
    }

    [Fact(DisplayName = "Com um buraco depois da seção, regravar só os itens sobe item e grupo omitido juntos, sem repetir ordem")]
    public async Task Handle_InscricaoGravadaComBuracoDepoisDaSecao_ItemEGrupoSobemJuntos()
    {
        int fimDaSecao = ConjuntoBasicoDaInscricao.Itens.Count - 3;
        (ProcessoSeletivo processo, DadoColetado baixaRenda) = ProcessoComInscricaoGravadaSemOsTresDados(fimDaSecao + 3, fimDaSecao);

        Result resultado = await RegravarSoOsItensAsync(processo, baixaRenda);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.DadosColetados.Where(f => f.FormularioId == processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Id).Select(static f => f.Ordem)
            .Concat(processo.GruposColetados.Select(static g => g.Ordem)).Should().OnlyHaveUniqueItems();
        processo.GruposColetados.Single().Ordem.Should().Be(fimDaSecao + 3);
        processo.DadosColetados.Single(static f => f.DadoCodigo == "BAIXA_RENDA").Ordem.Should().Be(baixaRenda.Ordem + 3);
    }

    [Fact(DisplayName = "Processo inexistente retorna ProcessoSeletivo.NaoEncontrado sem tocar no reader")]
    public async Task Handle_ProcessoInexistente_RetornaNaoEncontrado()
    {
        Guid processoId = Guid.CreateVersion7();
        Mocks mocks = NovosMocks(processo: null, processoId);
        DefinirDadosColetadosCommand command = new(processoId, PapelDoFormularioDeTeste.Habilitacao.Codigo(), []);

        Result resultado = await HandleAsync(mocks, command);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        await ConferirQueNadaFoiLidoNemGravadoAsync(mocks);
    }

    [Fact(DisplayName = "Processo inexistente é recusado antes da quantidade de itens, sem ler o catálogo nem gravar")]
    public async Task Handle_ProcessoInexistenteComItensAcimaDoTeto_RecusaPeloProcesso()
    {
        Guid processoId = Guid.CreateVersion7();
        Mocks mocks = NovosMocks(processo: null, processoId);

        Result resultado = await HandleAsync(mocks, new DefinirDadosColetadosCommand(processoId, PapelDoFormularioDeTeste.Habilitacao.Codigo(), ItensAcimaDoTeto()));

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        await ConferirQueNadaFoiLidoNemGravadoAsync(mocks);
    }

    [Fact(DisplayName = "Processo publicado é recusado antes da quantidade de itens, sem ler o catálogo nem gravar")]
    public async Task Handle_ProcessoPublicadoComItensAcimaDoTeto_RecusaPelaSituacao()
    {
        ProcessoSeletivo processo = ApoioDaCascataDeRemanejamento.NovoProcessoPublicado();
        Mocks mocks = NovosMocks(processo, processo.Id);

        Result resultado = await HandleAsync(mocks, new DefinirDadosColetadosCommand(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), ItensAcimaDoTeto()));

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.MutacaoPosPublicacaoBloqueada");
        await ConferirQueNadaFoiLidoNemGravadoAsync(mocks);
    }

    private static DadoColetadoInput[] ItensDaColetaValida() =>
    [
        EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").ComRotulo("Cor ou raça").DoTipo("ESCOLHA_UNICA").ComObrigatoriedade("NUNCA").Construir(),
        EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").ExibidoQuando([[Condicao("COR_RACA", "IGUAL", "PRETA")]]).Construir(),
    ];

    [Fact(DisplayName = "Coleta com pré-condição válida é aceita, persistida, e devolve 204 sem ETag em rascunho")]
    public async Task Handle_ColetaValida_DefineEPersiste()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);

        Result resultado = await HandleAsync(mocks, new DefinirDadosColetadosCommand(
            processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), ItensDaColetaValida()));

        resultado.IsSuccess.Should().BeTrue();
        processo.DadosColetados.Select(f => f.DadoCodigo).Should().BeEquivalentTo(["COR_RACA", "BAIXA_RENDA"]);
        await mocks.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Dois itens fora das seções do formulário saem juntos, cada um no seu campo")]
    public async Task Handle_ItensForaDeSecao_AcumulaAsRecusas()
    {
        Result resultado = await DefinirNaHabilitacaoAsync(
            ProcessoEmRascunho(),
            [
            EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").ComRotulo("Cor ou raça").DoTipo("ESCOLHA_UNICA").ComObrigatoriedade("NUNCA").NaSecao("INEXISTENTE").Construir(),
            EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").NaSecao("OUTRA").Construir(),
        ]);

        resultado.Errors.Select(static e => e.Field).Should().BeEquivalentTo(["itens[0].paginaCodigo", "itens[1].paginaCodigo"]);
    }

    [Fact(DisplayName = "Coletar dado desativado no catálogo é recusado quando o processo ainda não o coletava; já coletado, continua")]
    public async Task Handle_DadoDesativado_RecusaSoVinculoNovo()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
            [.. VocabularioSeed().Select(static f => f.Codigo == "BAIXA_RENDA" ? f with { Ativo = false } : f)]));
        DefinirDadosColetadosCommand coletaBaixaRenda = new(
            processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").Construir()]);

        (await HandleAsync(mocks, coletaBaixaRenda)).Error!.Code.Should().Be(VinculoCatalogoErrorCodes.DadoDesativado);

        processo.DefinirItens(
            [DadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0).ComRotulo("Baixa renda").Construir()], PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();
        (await HandleAsync(mocks, coletaBaixaRenda)).IsSuccess.Should().BeTrue("o dado já era coletado pelo processo");
    }

    private static DocumentoExigido ExigenciaQueComprovaBaixaRenda(Guid faseId) => DocumentoExigidoDeTeste.Novo()
        .NaFase(faseId)
        .ComTipoDeOrigem(CadastrosVivos.IdentidadeDe("LAUDO_MEDICO"))
        .ComTipo("LAUDO_MEDICO", "Laudo médico", "SAUDE")
        .NoFormulario(PapelDoFormularioDeTeste.Inscricao)
        .ComDadosComprovados(["BAIXA_RENDA"])
        .Criar().Value!;

    [Fact(DisplayName = "O dado pendente que uma exigência apenas comprova continua vínculo novo: coletá-lo num campo novo do formulário é recusado")]
    public async Task Handle_DadoPendenteSoComprovadoPorExigencia_ColetaNovaERecusada()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS comprovado", out Guid faseId);
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        DocumentoExigido exigencia = ExigenciaQueComprovaBaixaRenda(faseId);
        Result definida = processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]);
        definida.IsSuccess.Should().BeTrue(definida.Error?.Message);
        Mocks mocks = NovosMocks(processo, processo.Id);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
            [.. VocabularioSeed().Select(static f => f.Codigo == "BAIXA_RENDA" ? f with { ProtecaoAprovada = false } : f)]));
        DefinirDadosColetadosCommand coletaBaixaRenda = new(
            processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").Construir()]);

        (await HandleAsync(mocks, coletaBaixaRenda)).Error!.Code.Should().Be(VinculoCatalogoErrorCodes.DadoComProtecaoPendente);
    }

    private static DefinirDadosColetadosCommand ColetaDeCorRacaEBaixaRenda(ProcessoSeletivo processo) => new(
        processo.Id,
        PapelDoFormularioDeTeste.Habilitacao.Codigo(),
        [
            EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor ou raça").DoTipo("ESCOLHA_UNICA").ComObrigatoriedade("NUNCA").Construir(),
            EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").Construir(),
        ]);

    [Fact(DisplayName = "Dois dados pendentes de aprovação na mesma coleta devolvem uma recusa por dado, na ordem dos códigos")]
    public async Task Handle_DoisDadosPendentes_DevolveUmaRecusaPorDado()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
            [.. VocabularioSeed().Select(static f => f.Codigo is "BAIXA_RENDA" or "COR_RACA" ? f with { ProtecaoAprovada = false } : f)]));

        Result resultado = await HandleAsync(mocks, ColetaDeCorRacaEBaixaRenda(processo));

        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(VinculoCatalogoErrorCodes.DadoComProtecaoPendente, VinculoCatalogoErrorCodes.DadoComProtecaoPendente);
        resultado.Errors.Select(static e => e.Origem).Should().Equal("BAIXA_RENDA", "COR_RACA");
    }

    [Fact(DisplayName = "Coletar um dado derivado (MODALIDADE) é recusado como não coletável")]
    public async Task Handle_DadoDerivado_RetornaNaoColetavel()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        DefinirDadosColetadosCommand command = new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [EntradaDoDadoColetadoDeTeste.Coletando("MODALIDADE").ComRotulo("Modalidade").DoTipo("ESCOLHA_MULTIPLA").ComObrigatoriedade("NUNCA").Construir()]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ItemFormulario.DadoNaoColetavel");
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Dado de membro de grupo não é coletado como item do formulário")]
    public async Task Handle_DadoDeMembroDeGrupo_RetornaNaoColetavel()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
            [.. VocabularioSeed().Select(static f => f.Codigo == "BAIXA_RENDA" ? f with { Escopo = CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")) } : f)]));
        DefinirDadosColetadosCommand command = new(
            processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").Construir()]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.Error!.Code.Should().Be(ItemFormularioErrorCodes.DadoNaoColetavel);
    }

    [Fact(DisplayName = "Coletar um dado computado de atributo (RENDA_PER_CAPITA) é recusado como não coletável")]
    public async Task Handle_DadoComputado_RetornaNaoColetavel()
    {
        Result resultado = await DefinirNaHabilitacaoAsync(
            ProcessoEmRascunho(),
            [EntradaDoDadoColetadoDeTeste.Coletando("RENDA_PER_CAPITA").ComRotulo("Renda per capita").DoTipo("NUMERO").ComObrigatoriedade("NUNCA").Construir()]);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ItemFormulario.DadoNaoColetavel");
    }

    [Fact(DisplayName = "Dado fora do vocabulário é recusado como desconhecido, sem tradução")]
    public async Task Handle_DadoForaDoVocabulario_RetornaDesconhecido()
    {
        Result resultado = await DefinirNaHabilitacaoAsync(
            ProcessoEmRascunho(),
            [EntradaDoDadoColetadoDeTeste.Coletando("V").DoTipo("ESCOLHA_UNICA").ComObrigatoriedade("NUNCA").Construir()]);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ItemFormulario.DadoDesconhecido");
    }

    [Fact(DisplayName = "Pré-condição com operador incompatível com o domínio do dado citado é recusada")]
    public async Task Handle_OperadorIncompativel_RetornaErroSemantico()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);

        // COR_RACA é categórico: MAIOR_IGUAL não se aplica.
        DefinirDadosColetadosCommand command = new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(),
        [
            EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").ComRotulo("Cor ou raça").DoTipo("ESCOLHA_UNICA").ComObrigatoriedade("NUNCA").Construir(),
            EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").ExibidoQuando([[Condicao("COR_RACA", "MAIOR_IGUAL", "PRETA")]]).Construir(),
        ]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("PredicadoDnf.OperadorIncompativelComDominio");
    }

    [Fact(DisplayName = "Pré-condição que cita dado posterior na ordem é recusada pela estrutura do grafo (domínio)")]
    public async Task Handle_CitaDadoPosterior_RetornaErroDoDominio()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);

        // BAIXA_RENDA na ordem 0 cita COR_RACA (ordem 1, posterior).
        DefinirDadosColetadosCommand command = new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(),
        [
            EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").ExibidoQuando([[Condicao("COR_RACA", "IGUAL", "PRETA")]]).Construir(),
            EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 1).ComRotulo("Cor ou raça").DoTipo("ESCOLHA_UNICA").ComObrigatoriedade("NUNCA").Construir(),
        ]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("GrafoFormulario.CitaDadoPosterior");
    }

    [Theory(DisplayName = "TipoDeCampo incoerente com tipo do dado e a quantidade de valores do dado no catálogo é recusado")]
    [InlineData("COR_RACA", "SIM_OU_NAO", "COR_RACA é OPCAO com um valor só — só ESCOLHA_UNICA é coerente")]
    [InlineData("COR_RACA", "NUMERO", "COR_RACA é OPCAO com um valor só — NUMERO não é coerente com nenhuma opção")]
    [InlineData("COR_RACA", "ESCOLHA_MULTIPLA", "COR_RACA tem um valor só, não vários valores — só ESCOLHA_UNICA é coerente")]
    [InlineData("BAIXA_RENDA", "ESCOLHA_UNICA", "BAIXA_RENDA é SIM_OU_NAO — só SIM_OU_NAO é coerente")]
    [InlineData("BAIXA_RENDA", "NUMERO", "BAIXA_RENDA é SIM_OU_NAO — NUMERO não é coerente")]
    [InlineData("NOME_SOCIAL", "ESCOLHA_UNICA", "NOME_SOCIAL é TEXTO — só TEXTO é coerente")]
    [InlineData("BAIXA_RENDA", "TEXTO", "BAIXA_RENDA é SIM_OU_NAO — TEXTO não é coerente")]
    [InlineData("DATA_NASCIMENTO", "TEXTO", "DATA_NASCIMENTO é DATA — só DATA é coerente")]
    [InlineData("ENDERECO_RESIDENCIAL", "DATA", "ENDERECO_RESIDENCIAL é ENDERECO — só ENDERECO é coerente")]
    public async Task Handle_TipoDeCampoIncoerente_RetornaErroDeCoerencia(
        string dadoCodigo, string tipoDeCampoIncoerente, string motivo)
    {
        Result resultado = await DefinirNaHabilitacaoAsync(
            ProcessoEmRascunho(),
            [EntradaDoDadoColetadoDeTeste.Coletando(dadoCodigo).ComRotulo("Rótulo").DoTipo(tipoDeCampoIncoerente).ComObrigatoriedade("NUNCA").Construir()]);

        resultado.IsFailure.Should().BeTrue(motivo);
        resultado.Error!.Code.Should().Be("ItemFormulario.TipoDeCampoIncoerenteComDominio");
    }

    [Theory(DisplayName = "Obrigatoriedade é SEMPRE ou NUNCA sem predicado, ou QUANDO com ele; o resto é recusado no campo")]
    [InlineData("QUANDO", false)]
    [InlineData("SEMPRE", true)]
    [InlineData("OBRIGATORIO", false)]
    public async Task Handle_ObrigatoriedadeIncoerente_Recusa(string tipo, bool comPredicado)
    {
        Result resultado = await DefinirNaHabilitacaoAsync(
            ProcessoEmRascunho(),
            [
            EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").ComRotulo("Cor ou raça").DoTipo("ESCOLHA_UNICA").ComObrigatoriedade("NUNCA").Construir(),
            EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Baixa renda").ComObrigatoriedade(tipo, comPredicado ? [[Condicao("COR_RACA", "IGUAL", "PRETA")]] : null).Construir(),
        ]);

        resultado.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "itens[1].regras.obrigatoriedade",
            Error = new { Code = DadoColetadoErrorCodes.ObrigatoriedadeInvalida },
        });
    }

    private static DadoColetadoInput[] ItensComObrigatoriedadeQuando() =>
    [
        EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").ComRotulo("Cor ou raça").DoTipo("ESCOLHA_UNICA").Construir(),
        EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Baixa renda").ComObrigatoriedade("QUANDO", [[Condicao("COR_RACA", "IGUAL", "PRETA")]]).ComAjuda("Renda por pessoa da família").PedindoConfirmacao().Construir(),
    ];

    [Fact(DisplayName = "Obrigatoriedade QUANDO sobre campo anterior é aceita e congela o predicado")]
    public async Task Handle_ObrigatoriedadeQuando_Aceita()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Result resultado = await DefinirNaHabilitacaoAsync(processo, ItensComObrigatoriedadeQuando());

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        DadoColetado baixaRenda = processo.DadosColetados.Single(static f => f.DadoCodigo == "BAIXA_RENDA");
        baixaRenda.Obrigatoriedade.Tipo.Should().Be(TipoObrigatoriedade.Quando);
        baixaRenda.Obrigatoriedade.DadosCitados.Should().Equal("COR_RACA");
        baixaRenda.Ajuda.Should().Be("Renda por pessoa da família");
        baixaRenda.PedirConfirmacao.Should().BeTrue();
    }
}
