namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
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

    private static OcorrenciaDeGrupoInscricaoInput Ocorrencia(string id, string municipio) =>
        new(id, new Dictionary<string, JsonElement> { ["MUNICIPIO_MEMBRO"] = JsonSerializer.SerializeToElement(municipio) });

    private static void ConferirFamilia(FormularioDaInscricao visao)
    {
        IReadOnlyList<OcorrenciaDeGrupoInscricao> familia = visao.Preenchimento.Grupos["FAMILIA"];
        familia.Select(o => o.Id).Should().Equal("membro-1", "membro-2");
        familia.Select(o => o.Respostas["MUNICIPIO_MEMBRO"].GetString()).Should().Equal("1501402", "1504208");
    }

    [Fact]
    public async Task Handle_MunicipioRecebidoComoObjeto_RecusaForma()
    {
        Cenario cenario = CriarCenario(rascunho: true);
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, new InscricaoRequest(null, new Dictionary<string, JsonElement> { [Municipio] = MunicipioGravado }, null, null));
        resultado.Errors.Should().Contain(e => e.Field == Municipio && e.Error.Code == InscricaoErrorCodes.ValorForaDoTipo);
    }

    [Fact]
    public async Task Conferir_RascunhoComMunicipioGravadoComoObjeto_ContinuaRecusandoForma()
    {
        Cenario cenario = CriarCenario();
        PedidoDoRascunho pedido = await PedidoAsync(cenario);
        IReadOnlyList<FieldError> recusas = await new ConferenciaDoPedidoDoRascunho(new ConferenciaDoEnderecoDaInscricao(Substitute.For<IConferenciaEnderecoGeo>()))
            .RecusasAsync(pedido, CancellationToken.None);
        recusas.Should().Contain(e => e.Field == Municipio && e.Error.Code == InscricaoErrorCodes.ValorForaDoTipo);
    }

    private static async Task<PedidoDoRascunho> PedidoAsync(Cenario cenario)
    {
        Result<ContextoDaVersaoFixada> contexto = await new ContextoDaVersaoFixadaResolver(cenario.Processos, cenario.Codecs)
            .ResolverAsync(cenario.Inscricao.Formulario.VersaoFormularioId, ProcessoId, null, null, CancellationToken.None);
        return new PedidoDoRascunho(cenario.Inscricao, contexto.Value!, new EnvioDasRespostas(DivulgacaoDeTeste.DentroDoPeriodo, TimeZoneInfo.Utc),
            CorpoDoRascunho.De(new InscricaoRequest(null, null, null, null)).Value!);
    }

    internal static Task<Result<InscricaoDto>> SalvarAsync(Cenario cenario, InscricaoRequest request, TimeProvider? relogio = null) =>
        HandleComPrazo(new SalvarInscricaoCommand(ProcessoId, request, PrecondicaoIfMatch.DeTags([cenario.Inscricao.ETag])),
            Rascunho(cenario.Consultas, cenario.Processos, cenario.Codecs, relogio ?? DivulgacaoDeTeste.Relogio, cenario.Repositorio),
            cenario.Inscricoes, cenario.UnidadeDeTrabalho, UsuarioComCpf(PersonasDeTeste.KevinCarvalho), null,
            (cenario.Repositorio, new PrazoDoFormularioResolver(cenario.Processos, cenario.Codecs)));

    private static Cenario CriarCenario(bool fasePosterior = false, bool semAcrescimos = false, bool rascunho = false)
    {
        ProcessoSeletivo processo = CriarProcesso();
        if (fasePosterior)
            AcrescentarFormularioPosterior(processo);
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId);
        ConfiguracaoPublicada configuracao = DivulgacaoDeTeste.ConfiguracaoDe(processo);
        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(configuracao);
        Inscricao inscricao = Inscricao.Iniciar(ProcessoId, PersonasDeTeste.KevinCarvalho, "conta-1", "https://issuer", versao.Id, admitidas).Value!;
        if (!rascunho) inscricao = InscricaoEnviadaDeTeste.Enviar(inscricao);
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
        processo.DefinirFormulario(new FormularioDeclarado(codigo, fase, true), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Inscricao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();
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
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, fase], [], new([])).IsSuccess.Should().BeTrue();
        CodigoDoFormulario codigo = CodigoDoFormulario.Criar("DOCUMENTOS_POSTERIORES").Value!;
        processo.DefinirFormulario(new FormularioDeclarado(codigo, fase.Id, false), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Inscricao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();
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
