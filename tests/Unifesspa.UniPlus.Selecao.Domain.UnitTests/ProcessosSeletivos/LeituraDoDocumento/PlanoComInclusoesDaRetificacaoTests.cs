namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

public sealed class PlanoComInclusoesDaRetificacaoTests
{
    [Fact]
    public void AplicarDocumentoDaRetificacao_PartesNovas_AcrescentaSemAlterarExistentes()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FaseCronograma[] fases = [.. processo.CronogramaFases];
        EtapaProcesso[] etapas = [.. processo.Etapas];
        InclusoesLidas inclusoes = LerInclusoes(processo.Declaracao());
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
