namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

public sealed class PlanoComInclusoesDaRetificacaoTests
{
    private const string DadoComOpcoes = "EDICOES_DO_ENEM";
    [Fact]
    public void AplicarDocumentoDaRetificacao_FaseDaEtapaAlterada_ConservaEntidadesEDados()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        EtapaProcesso[] etapas = [.. processo.Etapas];
        EtapaProcesso etapa = etapas[0];
        (Guid, ChaveLocal, TipoEtapaSnapshot, CaraterEtapa, ReferenciaRegra?) dados = (etapa.Id, etapa.Chave, etapa.TipoEtapa, etapa.Carater, etapa.RegraConsolidacao);
        string?[] fases = [.. etapas.Select(e => e.FaseCodigo)];
        InclusoesLidas inclusoes = new([], [], OrigemNoDocumento.Identidade) { FasesDasEtapasMantidas = new Dictionary<Guid, string> { [etapa.Id] = "RESULTADO" } };
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null, inclusoes)).IsSuccess.Should().BeTrue();
        processo.Etapas.Should().Equal(etapas);
        (etapa.Id, etapa.Chave, etapa.TipoEtapa, etapa.Carater, etapa.RegraConsolidacao).Should().Be(dados);
        processo.Etapas.Select(e => e.FaseCodigo).Should().Equal(["RESULTADO", .. fases.Skip(1)]);
    }
    [Fact]
    public void AplicarDocumentoDaRetificacao_PartesNovas_AcrescentaSemAlterarExistentes()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FaseCronograma[] fases = [.. processo.CronogramaFases];
        EtapaProcesso[] etapas = [.. processo.Etapas];
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        FaseNoDocumento[] declaradas = [.. fases.Select((f, i) => Fase(i, f.Chave.Valor)), Fase(fases.Length, "fase_nova", "RESULTADO")];
        InclusoesLidas inclusoes = InclusoesDaRetificacao.Ler(Documento(declaradas) with { Etapas = [Etapa(0, "etapa_nova", fase: "fase_nova")] }, CadastrosCompletos(), configuracao);
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null, inclusoes)).IsSuccess.Should().BeTrue();
        processo.CronogramaFases.Should().Equal([.. fases, .. inclusoes.Fases]);
        processo.Etapas.Should().Equal([.. etapas, .. inclusoes.Etapas]);
        processo.CronogramaFases[0].Id.Should().Be(fases[0].Id);
        processo.Etapas[0].Id.Should().Be(etapas[0].Id);
        inclusoes.Fases.Single().Ordem.Should().BeGreaterThan(fases.Max(f => f.Ordem));
        inclusoes.Etapas.Single().Ordem.Should().BeGreaterThan(etapas.Max(e => e.Ordem));
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_BancasIncluidas_ConservaIdentidadeEPosicao()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FaseCronograma fase = processo.CronogramaFases[0];
        BancaRequerida existente = Banca("existente", TipoDeBanca.Heteroidentificacao);
        fase.IncluirBancas([existente]);
        Guid identificador = existente.Id;
        BancasIncluidasLidas bancas = BancasPara(fase.Chave.Valor);
        InclusoesLidas inclusoes = new([], [], OrigemNoDocumento.Identidade) { BancasIncluidas = bancas };
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null, inclusoes)).IsSuccess.Should().BeTrue();
        fase.BancasRequeridas.Single(b => b.Chave.Valor == "existente").Id.Should().Be(identificador);
        fase.BancasRequeridas.Select(b => (b.Chave.Valor, b.PosicaoNoTipo)).Should().BeEquivalentTo(
            [("banca_homologacao_inscricoes", 1), ("existente", 1), ("recurso", 1), ("hetero1", 2), ("hetero2", 3), ("bio1", 1), ("bio2", 2)]);
        bancas.DasFases[fase.Chave.Valor].Select(b => b.Item).Should().OnlyContain(b => b.RegraDeDeliberacao!.Integrantes == 3 && b.RegraDeDeliberacao.Quorum == 2);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_BancaIncluidaNaEtapa_ConservaAExistente()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        EtapaProcesso etapa = processo.Etapas[0];
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        BancaDaEtapa existente = Unifesspa.UniPlus.Selecao.Domain.Entities.BancaDaEtapa.Criar(ChaveLocal.Criar("existente").Value, tipo);
        etapa.DefinirBancas([existente]);
        BancaDaEtapa nova = Unifesspa.UniPlus.Selecao.Domain.Entities.BancaDaEtapa.Criar(ChaveLocal.Criar("nova").Value, tipo);
        BancasIncluidasLidas bancas = new(new Dictionary<string, IReadOnlyList<(BancaRequerida, int, ConferenciaDaBancaDeclarada)>>(),
            new Dictionary<string, IReadOnlyList<(BancaDaEtapa, int, ConferenciaDaBancaDeclarada)>> { [etapa.Chave.Valor] = [(nova, 0, new(nova.Chave, null, []))] }, OrigemNoDocumento.Identidade);
        InclusoesLidas inclusoes = new([], [], OrigemNoDocumento.Identidade) { BancasIncluidas = bancas };
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null, inclusoes)).IsSuccess.Should().BeTrue();
        etapa.Bancas.Select(b => (b.Id, b.PosicaoNoTipo)).Should().Equal((existente.Id, 1), (nova.Id, 2));
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_FormularioNovoERetirado_TrocaColecaoEVinculaAoProcesso()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        string faseInicial = processo.CronogramaFases.Single().Chave.Valor;
        AplicarColeta(processo, DocumentoComColetaNova(faseInicial, "ANTIGO"));
        FormularioProcesso retirado = processo.Declaracao().Coleta.Formularios.Single();
        Guid grupoRetirado = processo.GruposColetados.Should().ContainSingle().Subject.Id;
        Guid termoRetirado = processo.TermosExigidos.Should().ContainSingle().Subject.Id;
        AplicarColeta(processo, DocumentoComColetaNova(faseInicial));
        FormularioProcesso incluido = processo.Declaracao().Coleta.Formularios.Should().ContainSingle().Subject;
        ConferirTroca(processo, retirado, incluido, grupoRetirado, termoRetirado);
    }

    private static void ConferirTroca(ProcessoSeletivo processo, FormularioProcesso retirado, FormularioProcesso incluido, Guid grupoRetirado, Guid termoRetirado)
    {
        incluido.Codigo.Valor.Should().Be("NOVO");
        incluido.ProcessoSeletivoId.Should().Be(processo.Id);
        incluido.Id.Should().NotBe(retirado.Id);
        processo.GruposColetados.Should().NotContain(g => g.Id == grupoRetirado || g.FormularioId == retirado.Id);
        processo.TermosExigidos.Should().NotContain(t => t.Id == termoRetirado || t.FormularioId == retirado.Id);
        ConferirConteudo(processo, incluido);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_FormularioRetiradoEReincluido_PreservaOpcoesELimites()
    {
        ProcessoSeletivo processo = ProcessoComOpcoes();
        OpcaoDoDado[] opcoes = [.. processo.OpcoesDeclaradas];
        LimitesDeEscolhasDoDado[] limites = [.. processo.LimitesDeEscolhas];
        opcoes.Should().ContainSingle(o => o.DadoCodigo == DadoComOpcoes);
        limites.Should().ContainSingle(o => o.CodigoDoDado == DadoComOpcoes);
        DeclaracoesDoDocumento documento = DocumentoComOpcoes(processo.CronogramaFases.Single().Chave.Valor);
        AplicarColeta(processo, documento);
        ConferirFormularioEOpcoes(processo, opcoes, limites);
        AplicarColeta(processo, Documento());
        processo.Declaracao().Coleta.Formularios.Should().BeEmpty();
        ConferirOpcoes(processo, opcoes, limites);
        AplicarColeta(processo, documento);
        ConferirFormularioEOpcoes(processo, opcoes, limites);
    }

    private static void ConferirFormularioEOpcoes(ProcessoSeletivo processo, OpcaoDoDado[] opcoes, LimitesDeEscolhasDoDado[] limites)
    {
        processo.Declaracao().Coleta.Formularios.Should().ContainSingle().Which.Codigo.Valor.Should().Be("NOVO");
        ConferirOpcoes(processo, opcoes, limites);
    }

    private static void ConferirOpcoes(ProcessoSeletivo processo, OpcaoDoDado[] opcoes, LimitesDeEscolhasDoDado[] limites)
    {
        processo.OpcoesDeclaradas.Should().Equal(opcoes);
        processo.LimitesDeEscolhas.Should().Equal(limites);
    }

    private static ProcessoSeletivo ProcessoComOpcoes()
    {
        ProcessoSeletivo processo = ApoioDoEnemComCalculoLocal.ProcessoEnemLocal(
            [ApoioConformidadePublicabilidadeEstrutural.OfertaAmpla(10, ApoioConformidadePublicabilidadeEstrutural.GrupoTecnologica)]);
        Result<VersaoConfiguracao> publicacao = PublicarComDadosPadrao(processo, Relogio());
        publicacao.IsSuccess.Should().BeTrue(string.Join(", ", publicacao.Errors.Select(e => e.Error.Message)));
        return processo;
    }

    private static DeclaracoesDoDocumento DocumentoComOpcoes(string fase) => Documento() with
    {
        Formularios = [DoFormulario(0, "NOVO", fase).ComItens(Item(0, DadoComOpcoes, 1))],
        OpcoesDosDados = [new(0, DadoComOpcoes, [new(0, "2026", "2026")], null, 1)],
    };

    private static void AplicarColeta(ProcessoSeletivo processo, DeclaracoesDoDocumento documento)
    {
        ConfiguracaoDeclarada anterior = processo.Declaracao();
        InclusoesLidas inclusoes = InclusoesDaRetificacao.Ler(documento, CadastrosComTermo(), anterior);
        inclusoes.Recusas.Should().BeEmpty();
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null, inclusoes, Formularios: FormulariosDaRetificacao.De(documento, anterior)))
            .IsSuccess.Should().BeTrue();
    }

    private static void ConferirConteudo(ProcessoSeletivo processo, FormularioProcesso incluido)
    {
        processo.Campos.Select(static c => c.DadoCodigo).Should().BeEquivalentTo(Renda, RendaDoMembro);
        processo.DadosColetados.Should().ContainSingle().Which.DadoCodigo.Should().Be(Renda);
        processo.Campos.Should().OnlyContain(c => c.FormularioId == incluido.Id && c.ProcessoSeletivoId == processo.Id);
        processo.GruposColetados.Should().ContainSingle().Which.ProcessoSeletivoId.Should().Be(processo.Id);
        processo.GruposColetados.Single().FormularioId.Should().Be(incluido.Id);
        processo.GruposColetados.Single().Subitens.Should().ContainSingle()
            .Which.Should().BeSameAs(processo.Campos.Single(static c => c.DadoCodigo == RendaDoMembro));
        processo.TermosExigidos.Should().ContainSingle().Which.ProcessoSeletivoId.Should().Be(processo.Id);
        processo.TermosExigidos.Single().FormularioId.Should().Be(incluido.Id);
    }

    private static DeclaracoesDoDocumento DocumentoComColetaNova(string fase, string codigo = "NOVO") => Documento() with
    {
        Formularios = [DoFormulario(0, codigo, fase).ComItens(Item(0, Renda, 1))
            .ComGrupos(Grupo(0, "FAMILIARES", 2, Item(0, RendaDoMembro, 1)))
            .ComTermos(TermoExigido(0, "VERACIDADE", "TERMO_VERACIDADE", 1))],
    };

    private static CadastrosCitadosNoDocumento CadastrosComTermo()
    {
        CadastrosCitadosNoDocumento cadastros = CadastrosCompletos();
        return new(LidoEm)
        {
            TiposFase = cadastros.TiposFase,
            Unidades = cadastros.Unidades,
            TiposDeEtapa = cadastros.TiposDeEtapa,
            Catalogo = new()
            {
                DadosDoCandidato = new Dictionary<string, DadoDoCandidatoCitado>(CadastrosDaColeta().Catalogo.DadosDoCandidato)
                { [DadoComOpcoes] = Dado(DadoComOpcoes, TipoDoDado.Opcao) },
                VersoesDeTermo = new Dictionary<(string, int), VersaoTermoEscolhida> { [("TERMO_VERACIDADE", 1)] = Termo("TERMO_VERACIDADE", 1) }
            },
        };
    }

    private static BancasIncluidasLidas BancasPara(string fase) => new(
        new Dictionary<string, IReadOnlyList<(BancaRequerida, int, ConferenciaDaBancaDeclarada)>>
        {
            [fase] =
            [(Banca("recurso", TipoDeBanca.AnaliseDeRecursos), 4, new(ChaveLocal.Criar("recurso").Value, null, [])), (Banca("hetero1", TipoDeBanca.Heteroidentificacao), 3, new(ChaveLocal.Criar("hetero1").Value, null, [])),
             (Banca("hetero2", TipoDeBanca.Heteroidentificacao), 2, new(ChaveLocal.Criar("hetero2").Value, null, [])), (Banca("bio1", TipoDeBanca.AvaliacaoBiopsicossocial), 1, new(ChaveLocal.Criar("bio1").Value, null, [])),
             (Banca("bio2", TipoDeBanca.AvaliacaoBiopsicossocial), 0, new(ChaveLocal.Criar("bio2").Value, null, []))]
        },
        new Dictionary<string, IReadOnlyList<(BancaDaEtapa, int, ConferenciaDaBancaDeclarada)>>(), OrigemNoDocumento.Identidade);

    private static BancaRequerida Banca(string chave, TipoDeBanca tipo) => BancaRequerida.Criar(
        ChaveLocal.Criar(chave).Value, TiposDeBancaCopiadosDeTeste.De(tipo), [],
        RegraDeDeliberacao.Criar(new("COLEGIADA_COM_VOTACAO", 3, 1, new(2, "MAIORIA_ABSOLUTA", "VOTO_DA_PRESIDENCIA", "PRESIDENCIA_NO_QUORUM", null))).Value);

    [Fact]
    public void AplicarDocumentoDaRetificacao_SemInclusoes_PreservaColecoes()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FaseCronograma[] fases = [.. processo.CronogramaFases];
        EtapaProcesso[] etapas = [.. processo.Etapas];
        processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], []))).IsSuccess.Should().BeTrue();
        processo.CronogramaFases.Should().Equal(fases);
        processo.Etapas.Should().Equal(etapas);
    }

    [Fact]
    public void Ler_ExigenciaCitaEtapaIncluida_ResolveIdentificador()
    {
        ConfiguracaoDeclarada configuracao = NovoProcessoPublicado(Relogio(), out _).Declaracao();
        InclusoesLidas inclusoes = LerInclusoes(configuracao);
        DeclaracoesDoDocumento documento = Documento() with { Exigencias = new([Exigencia(0, "nova_exigencia", fase: "fase_nova", etapa: "etapa_nova")], []) };
        ExigenciasLidas exigencias = ExigenciasDaRetificacao.Ler(documento, CadastrosDasExigencias(),
            configuracao.ComPartesIncluidas(inclusoes.Fases, inclusoes.Etapas), new Dictionary<string, Guid>());
        exigencias.Exigencias.DocumentosExigidos.Single().ExigidoNaEtapaId.Should().Be(inclusoes.Etapas.Single().Id);
    }

    [Fact]
    public void Reunir_RecusasDasInclusoesEExigencias_PreservaPonteiros()
    {
        ConfiguracaoDeclarada configuracao = NovoProcessoPublicado(Relogio(), out _).Declaracao();
        DeclaracoesDoDocumento documento = Documento(Fase(4, "nova", "AUSENTE")) with
        { Exigencias = new([Exigencia(2, "nova_exigencia", tipo: "AUSENTE", fase: null)], []) };
        InclusoesLidas inclusoes = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        ExigenciasLidas exigencias = ExigenciasDaRetificacao.Ler(documento, CadastrosDasExigencias(), configuracao, new Dictionary<string, Guid>());
        OrigemNoDocumento origem = OrigemNoDocumento.Reunir([inclusoes.Origem, exigencias.Origem]);
        origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain("/cronograma/fases/4/tipoFaseCodigo");
        origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain("/documentosExigidos/exigencias/2/tipoDocumentoCodigo");
        ItensDaConferencia(configuracao, origem).Should().Contain(c => c.Contains("/cronograma/fases/4/tipoFaseCodigo", StringComparison.Ordinal));
        ItensDaConferencia(configuracao, origem).Should().Contain(c => c.Contains("/documentosExigidos/exigencias/2/tipoDocumentoCodigo", StringComparison.Ordinal));
    }

    private static IEnumerable<string> ItensDaConferencia(ConfiguracaoDeclarada configuracao, OrigemNoDocumento origem) =>
        ItensDasPartesRecusadas.Itens(configuracao.ComOrigemDoDocumento(origem)).Select(item => item.Codigo);

    private static InclusoesLidas LerInclusoes(ConfiguracaoDeclarada configuracao) => InclusoesDaRetificacao.Ler(
        Documento(Fase(0, "fase_nova", "RESULTADO")) with { Etapas = [Etapa(0, "etapa_nova", fase: "fase_nova")] },
        CadastrosCompletos(), configuracao);

    private static CadastrosCitadosNoDocumento CadastrosCompletos()
    {
        CadastrosCitadosNoDocumento fases = Cadastros();
        CadastrosCitadosNoDocumento etapas = CadastrosDasEtapas();
        return new(LidoEm) { TiposFase = fases.TiposFase, Unidades = fases.Unidades, TiposDeEtapa = etapas.TiposDeEtapa, Catalogo = etapas.Catalogo };
    }
}
