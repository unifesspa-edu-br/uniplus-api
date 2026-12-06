namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static SalvarDeTeste;

public sealed class SalvarCorrecaoFormaTests
{
    private const string Municipio = "NATURALIDADE_MUNICIPIO";
    private static JsonElement MunicipioGravado => ValorDeMunicipio.Gravado("1501402", "Belém");
    [Fact]
    public async Task Handle_FormularioAlteradoDentroDoPeriodo_GravaCorrecao()
    {
        Cenario cenario = CriarCenario();
        int revisao = cenario.Inscricao.Revisao;
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, PedidoDeAlteracao());
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await cenario.Repositorio.Received(1).GravarAsync(Arg.Any<CorrecoesDaInscricao>(), Arg.Any<CancellationToken>());
        await cenario.Inscricoes.Received(1).TentarAvancarRevisaoAsync(cenario.Inscricao.Id, revisao, false, Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Handle_FormularioAlteradoDepoisDoPeriodo_RecusaSemGravar()
    {
        Cenario cenario = CriarCenario();
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, PedidoDeAlteracao(), DepoisDoPeriodo());
        resultado.Errors.Should().ContainSingle(e => e.Error.Code == FormularioProcessoErrorCodes.EnvioForaDoPrazo);
        cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
        await cenario.Repositorio.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
        await cenario.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
    }
    [Fact]
    public async Task Handle_InscricaoIdenticaDepoisDoPeriodo_AceitaSemCriarCorrecao()
    {
        Cenario cenario = CriarCenario();
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, new InscricaoRequest(null, null, null, null), DepoisDoPeriodo());
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Correcoes.Novas.Should().BeEmpty();
        cenario.UnidadeDeTrabalho.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }
    [Fact]
    public async Task Handle_FormularioAbertoAlteradoComCorrecaoDeOutroEncerrado_PreservaCorrecaoExistente()
    {
        Cenario cenario = await CenarioComCorrecaoEmFormularioEncerradoAsync();
        CorrecaoPendente anterior = cenario.Correcoes.Todas.Single();
        ConferirCorrecaoDeArquivo(anterior);
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, PedidoDeAlteracao());
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Correcoes.Todas.Should().Contain(anterior);
        cenario.Correcoes.Alteradas.Should().ContainSingle().Which.Should().BeSameAs(anterior);
        cenario.Correcoes.FormulariosComConteudoAlterado.Should().NotContain("ESCOLHAS");
        ConferirMetadadosCompletos(anterior);
        cenario.Correcoes.Novas.Should().ContainSingle(c => c.PreenchimentoId != anterior.PreenchimentoId);
        resultado.Value!.Formulario.Respostas["APELIDO"].GetString().Should().Be("Teste");
        await cenario.Repositorio.Received(1).GravarAsync(cenario.Correcoes, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("1501402", true)]
    [InlineData("1504208", false)]
    public async Task Handle_CorrecaoDeArquivoComMunicipio_PrazoDependeDoCodigo(string codigo, bool igual)
    {
        Cenario cenario = CenarioComMunicipioEncerrado();
        InscricaoRequest pedido = new(null, new Dictionary<string, JsonElement>
        { [Municipio] = JsonSerializer.SerializeToElement(codigo), ["PREFERENCIA_TESTE"] = JsonSerializer.SerializeToElement("BRANCA") }, null, null);
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, pedido);
        resultado.IsSuccess.Should().Be(igual);
        cenario.Correcoes.FormulariosComConteudoAlterado.Contains("INSCRICAO").Should().Be(!igual);
        if (!igual) resultado.Errors.Should().Contain(e => e.Error.Code == FormularioProcessoErrorCodes.EnvioForaDoPrazo);
    }

    private static Cenario CenarioComMunicipioEncerrado()
    {
        ProcessoSeletivo processo = CriarProcesso();
        AcrescentarFormularioDeEscolha(processo);
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId);
        ConfiguracaoPublicada configuracao = DivulgacaoDeTeste.ConfiguracaoDe(processo);
        configuracao.Coleta.Formularios.Single(f => f.Codigo.Valor == "INSCRICAO")
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1)));
        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(configuracao);
        Inscricao inscricao = InscricaoEnviadaDeTeste.Enviar(Inscricao.Iniciar(ProcessoId, PersonasDeTeste.KevinCarvalho, "conta-1", "https://issuer", versao.Id, admitidas).Value!);
        Cenario cenario = PrepararRepositorios(ComRespostas(inscricao, admitidas), versao, configuracao, admitidas);
        ConfigurarOpcoesCongeladas(cenario, versao);
        return ComCorrecaoDeMunicipio(cenario);
    }

    private static Cenario ComCorrecaoDeMunicipio(Cenario cenario)
    {
        Guid inscricaoId = cenario.Inscricao.Id;
        Dictionary<string, Guid> ids = new() { ["INSCRICAO"] = Guid.NewGuid(), ["ESCOLHAS"] = Guid.NewGuid() };
        CorrecoesDaInscricao temporarias = new(inscricaoId, ids, []);
        temporarias.MarcarRetirada("INSCRICAO", Guid.NewGuid(), cenario.Inscricao.Formulario);
        CorrecoesDaInscricao persistidas = new(inscricaoId, ids, temporarias.Todas);
        cenario.Repositorio.ObterDaInscricaoAsync(inscricaoId, Arg.Any<CancellationToken>()).Returns(persistidas);
        return cenario with { Correcoes = persistidas };
    }

    private static void ConferirMetadadosCompletos(CorrecaoPendente correcao)
    {
        correcao.Formulario.FormulariosDasRespostas.FormularioDoDado("PREFERENCIA_TESTE").Should().Be("ESCOLHAS");
        correcao.Formulario.DefinicoesDasRespostas["PREFERENCIA_TESTE"].OpcoesPermitidas.Should().BeEquivalentTo("BRANCA", "PRETA");
    }

    private static void ConferirCorrecaoDeArquivo(CorrecaoPendente correcao)
    {
        correcao.Formulario.FormulariosDasRespostas.FormularioDoDado("PREFERENCIA_TESTE").Should().BeNull();
        correcao.Formulario.DefinicoesDasRespostas.Should().NotContainKey("PREFERENCIA_TESTE");
        correcao.ArquivosRetirados.Should().ContainSingle();
    }
    [Fact]
    public async Task Handle_CampoDeFaseQueNaoColetaInscricao_RecusaSemGravar()
    {
        Cenario cenario = CriarCenario(fasePosterior: true);
        InscricaoRequest pedido = new(null, new Dictionary<string, JsonElement> { ["OUTRO"] = JsonSerializer.SerializeToElement("Teste") }, null, null);
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, pedido);
        resultado.Errors.Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.DadoForaDoFormulario && e.Error.Message.Contains("não pertence ao formulário desta inscrição", StringComparison.Ordinal));
        await cenario.Repositorio.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
        await cenario.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
    }

    [Fact]
    public void Configuracao_PrazoHerdadoDaInscricao_NaoTemCausasDeRecusa()
    {
        ProcessoSeletivo processo = CriarProcesso();
        Result<ConfiguracaoAptaACongelar> resultado = ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo));
        resultado.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Configuracao_ComFormularioDeFasePosterior_NaoTemCausasDeRecusa()
    {
        ProcessoSeletivo processo = CriarProcesso();
        AcrescentarFormularioPosterior(processo);
        Result<ConfiguracaoAptaACongelar> resultado = ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo));
        resultado.Errors.Should().BeEmpty();
    }

    private static RelogioFixo DepoisDoPeriodo() => new(DivulgacaoDeTeste.FimDoPeriodo.AddDays(1));

    private static InscricaoRequest PedidoDeAlteracao() => new(null,
        new Dictionary<string, JsonElement> { ["APELIDO"] = JsonSerializer.SerializeToElement("Teste") }, null, null);

    [Fact]
    public async Task Handle_MunicipioEGrupoGravados_MantemRespostasNaCorrecao()
    {
        Cenario cenario = CriarCenario();
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, new InscricaoRequest(null, new Dictionary<string, JsonElement> { ["APELIDO"] = JsonSerializer.SerializeToElement("Teste") }, null, null));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        FormularioDaInscricao formulario = cenario.Correcoes.Sobre(cenario.Inscricao.Formulario);
        formulario.Preenchimento.Respostas["APELIDO"].GetString().Should().Be("Teste");
        JsonElement.DeepEquals(formulario.Preenchimento.Respostas[Municipio], MunicipioGravado).Should().BeTrue();
        JsonElement.DeepEquals(formulario.Preenchimento.Grupos["FAMILIA"].Single().Respostas["MUNICIPIO_MEMBRO"], MunicipioGravado).Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_RespostaOuGrupoAusenteNoEnvio_PreservaNaCorrecao(bool grupo)
    {
        Cenario cenario = CriarCenario(semAcrescimos: true);
        cenario.Inscricao.Formulario.DefinicoesDasRespostas.Should().NotContainKeys("APELIDO", "MUNICIPIO_MEMBRO");
        Dictionary<string, JsonElement>? respostas = grupo ? null : new() { ["APELIDO"] = JsonSerializer.SerializeToElement("Teste") };
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>? grupos = grupo ? new()
        { ["FAMILIA"] = [Ocorrencia("membro-1", "1501402"), Ocorrencia("membro-2", "1504208")] } : null;
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, new InscricaoRequest(null, respostas, grupos, null));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        FormularioDaInscricao visao = cenario.Correcoes.Sobre(cenario.Inscricao.Formulario);
        if (grupo) ConferirFamilia(visao);
        else visao.Preenchimento.Respostas["APELIDO"].GetString().Should().Be("Teste");
        visao.DefinicoesDasRespostas.Should().ContainKey(grupo ? "MUNICIPIO_MEMBRO" : "APELIDO");
    }

    private static OcorrenciaDeGrupoInscricaoInput Ocorrencia(string id, string municipio) =>
        new(id, new Dictionary<string, JsonElement> { ["MUNICIPIO_MEMBRO"] = JsonSerializer.SerializeToElement(municipio) });

    private static void ConferirFamilia(FormularioDaInscricao visao)
    {
        IReadOnlyList<OcorrenciaDeGrupoInscricao> familia = visao.Preenchimento.Grupos["FAMILIA"];
        familia.Select(o => o.Id).Should().Equal("membro-1", "membro-2");
        familia.Select(o => o.Respostas["MUNICIPIO_MEMBRO"].GetString()).Should().Equal("1501402", "1504208");
    }

    [Fact]
    public async Task Handle_MunicipiosEnviadosNovamentePorCodigo_NaoCriaCorrecao()
    {
        Cenario cenario = CriarCenario();
        Dictionary<string, JsonElement> respostas = new() { [Municipio] = JsonDocument.Parse("\"1501402\"").RootElement.Clone() };
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> grupos = new()
        {
            ["FAMILIA"] = [new("membro-1", new Dictionary<string, JsonElement> { ["MUNICIPIO_MEMBRO"] = JsonDocument.Parse("\"1501402\"").RootElement.Clone() })],
        };
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, new InscricaoRequest(null, respostas, grupos, null));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Correcoes.Novas.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_MunicipioRecebidoComoObjeto_RecusaForma()
    {
        Cenario cenario = CriarCenario();
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, new InscricaoRequest(null, new Dictionary<string, JsonElement> { [Municipio] = MunicipioGravado }, null, null));
        resultado.Errors.Should().Contain(e => e.Field == Municipio && e.Error.Code == InscricaoErrorCodes.ValorForaDoTipo);
    }

    [Fact]
    public async Task Conferir_RascunhoComMunicipioGravadoComoObjeto_ContinuaRecusandoForma()
    {
        Cenario cenario = CriarCenario();
        PedidoDoRascunho pedido = await PedidoAsync(cenario);
        IReadOnlyList<FieldError> recusas = await new ConferenciaDoPedidoDoRascunho(new ConferenciaDoEnderecoDaInscricao(Substitute.For<IConferenciaEnderecoGeo>()))
            .RecusasAsync(pedido with { Correcoes = null }, CancellationToken.None);
        recusas.Should().Contain(e => e.Field == Municipio && e.Error.Code == InscricaoErrorCodes.ValorForaDoTipo);
    }

    private static async Task<PedidoDoRascunho> PedidoAsync(Cenario cenario)
    {
        Result<ContextoDaVersaoFixada> contexto = await new ContextoDaVersaoFixadaResolver(cenario.Processos, cenario.Codecs)
            .ResolverAsync(cenario.Inscricao.Formulario.VersaoFormularioId, ProcessoId, null, null, CancellationToken.None);
        return new PedidoDoRascunho(cenario.Inscricao, contexto.Value!, new EnvioDasRespostas(DivulgacaoDeTeste.DentroDoPeriodo, TimeZoneInfo.Utc),
            CorpoDoRascunho.De(new InscricaoRequest(null, null, null, null)).Value!)
        { Correcoes = cenario.Correcoes };
    }

    internal static Task<Result<InscricaoDto>> SalvarAsync(Cenario cenario, InscricaoRequest request, TimeProvider? relogio = null) =>
        HandleComPrazo(new SalvarInscricaoCommand(ProcessoId, request, PrecondicaoIfMatch.DeTags([cenario.Inscricao.ETag])),
            Rascunho(cenario.Consultas, cenario.Processos, cenario.Codecs, relogio ?? DivulgacaoDeTeste.Relogio, cenario.Repositorio),
            cenario.Inscricoes, cenario.UnidadeDeTrabalho, UsuarioComCpf(PersonasDeTeste.KevinCarvalho), null,
            (cenario.Repositorio, new PrazoDoFormularioResolver(cenario.Processos, cenario.Codecs, DivulgacaoDeTeste.Fuso())));

    private static Cenario CriarCenario(bool fasePosterior = false, bool semAcrescimos = false)
    {
        ProcessoSeletivo processo = CriarProcesso();
        if (fasePosterior)
            AcrescentarFormularioPosterior(processo);
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId);
        ConfiguracaoPublicada configuracao = DivulgacaoDeTeste.ConfiguracaoDe(processo);
        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(configuracao);
        Inscricao inscricao = InscricaoEnviadaDeTeste.Enviar(Inscricao.Iniciar(ProcessoId, PersonasDeTeste.KevinCarvalho, "conta-1", "https://issuer", versao.Id, admitidas).Value!);
        Inscricao enviada = ComRespostas(inscricao, admitidas);
        return PrepararRepositorios(semAcrescimos ? SemAcrescimos(enviada) : enviada, versao, configuracao, admitidas);
    }

    private static Task<Cenario> CenarioComCorrecaoEmFormularioEncerradoAsync()
    {
        ProcessoSeletivo processo = CriarProcesso();
        AcrescentarFormularioDeEscolha(processo);
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId);
        ConfiguracaoPublicada configuracao = DivulgacaoDeTeste.ConfiguracaoDe(processo);
        configuracao.Coleta.Formularios.Single(f => f.Codigo.Valor == "ESCOLHAS")
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1)));
        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(configuracao);
        Inscricao inscricao = InscricaoEnviadaDeTeste.Enviar(Inscricao.Iniciar(ProcessoId, PersonasDeTeste.KevinCarvalho, "conta-1", "https://issuer", versao.Id, admitidas).Value!);
        Cenario cenario = PrepararRepositorios(ComRespostas(inscricao, admitidas), versao, configuracao, admitidas);
        ConfigurarOpcoesCongeladas(cenario, versao);
        return Task.FromResult(ComCorrecaoPersistida(cenario));
    }

    internal static void ConfigurarOpcoesCongeladas(Cenario cenario, VersaoConfiguracao versao)
    {
        Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valores = new()
        { ["PREFERENCIA_TESTE"] = [new("BRANCA", "Branca", 0), new("PRETA", "Preta", 1)] };
        EnvelopeReidratado envelope = new(cenario.Configuracao,
            DadosEdital.Criar("001/2026", DivulgacaoDeTeste.InicioDoPeriodo, DivulgacaoDeTeste.FimDoPeriodo, Guid.NewGuid()).Value!,
            new string('a', 64), "America/Belem", null, null, new DadosDeCatalogoDaConfiguracaoPublicada(ValoresSelecionaveisCongelados: valores));
        cenario.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(envelope));
    }

    internal static void AcrescentarFormularioDeEscolha(ProcessoSeletivo processo)
    {
        CodigoDoFormulario codigo = CodigoDoFormulario.Criar("ESCOLHAS").Value!;
        Guid fase = processo.CronogramaFases.Single(f => f.ColetaInscricao).Id;
        processo.DefinirFormulario(new FormularioDeclarado(codigo, fase, true), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Inscricao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Inscricao)).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
        DadoColetado escolha = DadoColetadoDeTeste.Coletando("PREFERENCIA_TESTE", 0).ComRotulo("Cor ou raça")
            .DoTipo(TipoDeCampo.EscolhaUnica).NaSecao(FormularioDeTeste.Secao)
            .ComRestricoes(new OpcoesPermitidas([new OpcoesCondicionadas(null, ["BRANCA", "PRETA"])])).Construir();
        Result resultado = processo.DefinirDadosColetados(codigo, [escolha], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    private static Cenario ComCorrecaoPersistida(Cenario cenario)
    {
        FormularioDaInscricao original = cenario.Inscricao.Formulario;
        FormularioDaInscricao relido = SemCampoNaoRespondido(original);
        Guid preenchimentoDeEscolhas = Guid.NewGuid();
        Dictionary<string, Guid> preenchimentos = new() { ["ESCOLHAS"] = preenchimentoDeEscolhas, [original.FormulariosDasRespostas.FormularioDoDado("APELIDO")!] = Guid.NewGuid() };
        CorrecoesDaInscricao temporarias = new(cenario.Inscricao.Id, preenchimentos, []);
        temporarias.MarcarRetirada("ESCOLHAS", Guid.NewGuid(), relido);
        CorrecaoPendente correcao = temporarias.Todas.Single();
        CorrecoesDaInscricao persistidas = new(cenario.Inscricao.Id, preenchimentos, [correcao]);
        cenario.Repositorio.ObterDaInscricaoAsync(cenario.Inscricao.Id, Arg.Any<CancellationToken>()).Returns(persistidas);
        return cenario with { Correcoes = persistidas };
    }

    private static FormularioDaInscricao SemCampoNaoRespondido(FormularioDaInscricao original)
    {
        FormulariosDasRespostas mapa = new(original.FormulariosDasRespostas.Dados.Where(p => p.Key != "PREFERENCIA_TESTE"),
            original.FormulariosDasRespostas.Grupos, original.FormulariosDasRespostas.FasesDosFormularios);
        Dictionary<string, DefinicaoDaResposta> definicoes = original.DefinicoesDasRespostas
            .Where(p => p.Key != "PREFERENCIA_TESTE").ToDictionary();
        return FormularioDaInscricao.Reidratar(original.VersaoFormularioId, original.Preenchimento, original.Derivados, definicoes, mapa);
    }

    internal static ProcessoSeletivo CriarProcesso()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — Correção");
        DadoColetado apelido = DadoColetadoDeTeste.Coletando("APELIDO", 1).ComRotulo("Apelido").DeTexto("LIVRE").Construir();
        processo.DefinirItens([Campo(Municipio), apelido], grupos: [Grupo()]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static void AcrescentarFormularioPosterior(ProcessoSeletivo processo)
    {
        FaseCronograma fase = FasePosterior();
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, fase], []).IsSuccess.Should().BeTrue();
        CodigoDoFormulario codigo = CodigoDoFormulario.Criar("DOCUMENTOS_POSTERIORES").Value!;
        processo.DefinirFormulario(new FormularioDeclarado(codigo, fase.Id, false), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Inscricao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Inscricao)).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
        DadoColetado item = DadoColetadoDeTeste.Coletando("OUTRO", 0).ComRotulo("Outro").DeTexto("LIVRE").NaSecao(FormularioDeTeste.Secao).Construir();
        processo.DefinirDadosColetados(codigo, [item], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();
    }

    private static FaseCronograma FasePosterior() => FaseCronograma.Criar(ChaveLocal.Criar("fase_posterior").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "DOCUMENTOS_POSTERIORES", OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, DivulgacaoDeTeste.FimDoPeriodo.AddDays(1), DivulgacaoDeTeste.FimDoPeriodo.AddDays(2), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], RegraRecurso: null), []).Value!;

    private static DadoColetado Campo(string codigo) => DadoColetadoDeTeste.Coletando(codigo, 0).ComRotulo("Município")
        .DoTipo(TipoDeCampo.Municipio).ComObrigatoriedade(Obrigatoriedade.Nunca).ComRestricoes(new MunicipiosDaUf("NATURALIDADE_UF")).Construir();

    private static GrupoColetado Grupo() => GrupoColetadoDeTeste.Agrupando("FAMILIA", 2).ComOcorrencias(0, null)
        .ComObrigatoriedade(Obrigatoriedade.Nunca).ComCampos(Campo("MUNICIPIO_MEMBRO")).Construir();

    private static Inscricao ComRespostas(Inscricao inscricao, RespostasAdmitidas admitidas)
    {
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(inscricao.Formulario.Preenchimento.Opcoes,
            new Dictionary<string, JsonElement> { [Municipio] = MunicipioGravado },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { ["FAMILIA"] = [new("membro-1", new Dictionary<string, JsonElement> { ["MUNICIPIO_MEMBRO"] = MunicipioGravado })] }, []);
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(inscricao.Formulario.VersaoFormularioId, preenchimento,
            inscricao.Formulario.Derivados, admitidas.Definicoes, admitidas.Formularios);
        return Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId, inscricao.Titular, inscricao.Estado, formulario,
            inscricao.Revisao, new DatasDeGravacaoDaInscricao(inscricao.CreatedAt, inscricao.UpdatedAt));
    }

    private static Inscricao SemAcrescimos(Inscricao inscricao)
    {
        FormularioDaInscricao original = inscricao.Formulario;
        FormulariosDasRespostas mapa = new(original.FormulariosDasRespostas.Dados.Where(p => p.Key != "APELIDO"),
            [], original.FormulariosDasRespostas.FasesDosFormularios);
        PreenchimentoDoCandidato preenchimento = original.Preenchimento.ComGrupos(new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>());
        Dictionary<string, DefinicaoDaResposta> definicoes = original.DefinicoesDasRespostas
            .Where(p => p.Key is not ("APELIDO" or "MUNICIPIO_MEMBRO")).ToDictionary();
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(original.VersaoFormularioId, preenchimento, original.Derivados, definicoes, mapa);
        return Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId, inscricao.Titular, inscricao.Estado, formulario,
            inscricao.Revisao, new DatasDeGravacaoDaInscricao(inscricao.CreatedAt, inscricao.UpdatedAt));
    }

    internal static Cenario PrepararRepositorios(Inscricao inscricao, VersaoConfiguracao versao, ConfiguracaoPublicada configuracao, RespostasAdmitidas admitidas)
    {
        IInscricaoRepository inscricoes = Substitute.For<IInscricaoRepository>();
        IConsultasDaInscricaoDoDono consultas = Substitute.For<IConsultasDaInscricaoDoDono>();
        consultas.ConfigurarLeituraDoDono(inscricao);
        inscricoes.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, false, Arg.Any<CancellationToken>()).Returns(true);
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        DivulgacaoDeTeste.ConfigurarVersao(processos, codecs, versao, configuracao);
        Dictionary<string, Guid> preenchimentos = new() { [admitidas.Formularios.FormularioDoDado(Municipio)!] = Guid.NewGuid() };
        if (admitidas.Formularios.FormularioDoDado("OUTRO") is { } outro) preenchimentos[outro] = Guid.NewGuid();
        CorrecoesDaInscricao correcoes = new(inscricao.Id, preenchimentos, []);
        ICorrecaoPendenteRepository repositorio = Substitute.For<ICorrecaoPendenteRepository>();
        repositorio.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(correcoes);
        return new(inscricao, inscricoes, processos, codecs, repositorio, correcoes, Substitute.For<IUnitOfWork>()) { Consultas = consultas, Configuracao = configuracao };
    }

    internal sealed record Cenario(Inscricao Inscricao, IInscricaoRepository Inscricoes, IProcessoSeletivoRepository Processos,
        IRegistroCodecsEnvelope Codecs, ICorrecaoPendenteRepository Repositorio, CorrecoesDaInscricao Correcoes, IUnitOfWork UnidadeDeTrabalho)
    {
        public required IConsultasDaInscricaoDoDono Consultas { get; init; }
        public required ConfiguracaoPublicada Configuracao { get; init; }
    }
}
