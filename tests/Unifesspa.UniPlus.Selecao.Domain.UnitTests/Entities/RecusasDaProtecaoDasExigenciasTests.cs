namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecusasDaProtecaoDasExigenciasTests
{
    private const string DadoSensivel = "TIPO_DEFICIENCIA";
    private const string DadoPessoal = "RENDA_PER_CAPITA";

    private static readonly FormatosPermitidos Qualquer = FormatosPermitidos.Criar(true, null).Value!;

    private static FaseCronograma Inscricao() => FaseCronograma.Criar(Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar("INSCRICAO", PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static DadoColetado Dado(string codigo, int ordem, string classificacao) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao(classificacao).Construir();

    private static DocumentoExigido Exigencia(
        Guid faseId, string tipo, ClassificacaoDeProtecao protecao, string[]? comprova = null, CondicaoGatilho[]? gatilho = null) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), tipo, tipo, "SAUDE", ProtecaoDoDocumentoDeTeste.De(protecao)))
            .ComMomento(new MomentoDaExigencia(faseId, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(gatilho is { Length: > 0 } ? Aplicabilidade.Condicional : Aplicabilidade.Geral, gatilho ?? []))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null, null))
            .ComDados(comprova)
            .Criar().Value!;

    private static ProcessoSeletivo Processo(params Func<Guid, DocumentoExigido>[] exigencias)
    {
        FaseCronograma inscricao = Inscricao();
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: inscricao);
        processo.DefinirItens([Dado(DadoSensivel, 0, "SENSIVEL")]).IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos(
            [.. exigencias.Select((e, i) => RegraDeComprovacao.CriarRegraDeDocumento(e(inscricao.Id), i).Value!)])
            .IsSuccess.Should().BeTrue();
        return processo;
    }

    /// <summary>O catálogo como a publicação o lê: a renda per capita é derivada, e nenhum formulário a coleta.</summary>
    private static readonly Dictionary<string, ClassificacaoDeProtecao> Catalogo = new(StringComparer.Ordinal)
    {
        [DadoSensivel] = ClassificacaoDeProtecao.Sensivel,
        [DadoPessoal] = ClassificacaoDeProtecao.Pessoal,
    };

    private static readonly ProtecaoVigenteDasExigencias ComCatalogo = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());


    [Fact]
    public void DadosForaDoProcesso_EmExigenciasDiferentes_DevolveTodasAsCausas()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Pessoal, ["FORA_A"]),
            f => Exigencia(f, "TIPO_B", ClassificacaoDeProtecao.Pessoal, ["FORA_B"]));
        IReadOnlyList<FieldError> causas = ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(processo.Declaracao(), ComCatalogo);
        causas.Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            ("documentosExigidos.exigencias[0].dadosComprovados[0]", DocumentoExigido.DadoComprovadoForaDoProcesso, "FORA_A"),
            ("documentosExigidos.exigencias[1].dadosComprovados[0]", DocumentoExigido.DadoComprovadoForaDoProcesso, "FORA_B"));
    }

    [Fact]
    public void DadosForaDoProcesso_NaMesmaExigencia_PreservaOrdemDosDados()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Pessoal, ["FORA_Z", "FORA_A"]));
        IReadOnlyList<FieldError> causas = ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(processo.Declaracao(), ComCatalogo);
        causas.Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            ("documentosExigidos.exigencias[0].dadosComprovados[0]", DocumentoExigido.DadoComprovadoForaDoProcesso, "FORA_Z"),
            ("documentosExigidos.exigencias[0].dadosComprovados[1]", DocumentoExigido.DadoComprovadoForaDoProcesso, "FORA_A"));
    }

    [Fact]
    public void ProtecaoInsuficiente_EmDuasExigencias_DevolveTodasAsCausas()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Pessoal, [DadoSensivel]),
            f => Exigencia(f, "TIPO_B", ClassificacaoDeProtecao.Pessoal, [DadoSensivel]));
        IReadOnlyList<FieldError> causas = ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(processo.Declaracao(), ComCatalogo);
        causas.Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            ("documentosExigidos.exigencias[0]", ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado, DadoSensivel),
            ("documentosExigidos.exigencias[1]", ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado, DadoSensivel));
    }

    [Fact]
    public void UnicoDadoForaDoProcesso_NaoGeraOutraRecusaDeProtecao()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Publico, ["FORA"]));
        ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(processo.Declaracao(), ComCatalogo).Should().ContainSingle();
        ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(processo.Declaracao(), ComCatalogo).Should().BeEmpty();
    }

    [Fact]
    public void ExigenciaRecusadaPelaAprovacao_NaoDeslocaPosicaoSeguinte()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Pessoal, ["FORA"]),
            f => Exigencia(f, "TIPO_B", ClassificacaoDeProtecao.Pessoal, [DadoSensivel, "FORA"]));
        ProtecaoVigenteDasExigencias protecao = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid> { processo.Declaracao().Exigencias.DocumentosExigidos[0].Id });
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, protecao).Select(c => c.Field)
            .Should().Equal("documentosExigidos.exigencias[1].dadosComprovados[1]");
        ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(configuracao, protecao).Select(c => c.Field)
            .Should().Equal("documentosExigidos.exigencias[1]");
    }

    [Theory]
    [InlineData("FORA", false, true)]
    [InlineData(DadoSensivel, true, false)]
    [InlineData(DadoPessoal, false, false)]
    public void Painel_CadaItem_RefleteSuaLista(string dado, bool protecaoVermelha, bool foraVermelho)
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Pessoal, [dado]));
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        IReadOnlyList<ItemConformidade> itens = ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Com(protecao: ComCatalogo));
        itens.Single(i => i.Codigo == "exigencia_dado_comprovado_fora_do_processo").Ok.Should().Be(!foraVermelho);
        itens.Single(i => i.Codigo == "exigencia_menos_protegida_que_dado_comprovado").Ok.Should().Be(!protecaoVermelha);
        (ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, ComCatalogo).Count > 0).Should().Be(foraVermelho);
        (ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(configuracao, ComCatalogo).Count > 0).Should().Be(protecaoVermelha);
    }

    [Fact]
    public void ExigenciasForaDaOrdemCanonica_PonteiroApontaPosicaoEnviada()
    {
        ExigenciasLidas lidas = ExigenciasLidasDeTeste.Ler(
            ExigenciasLidasDeTeste.Exigencia(0, "invalida", tipo: "INEXISTENTE"),
            ExigenciasLidasDeTeste.Exigencia(1, "z", tipo: ExigenciasLidasDeTeste.Residencia) with { DadosComprovados = ["FORA"] },
            ExigenciasLidasDeTeste.Exigencia(2, "a") with { DadosComprovados = [DadoSensivel] });
        ConfiguracaoDeclarada baseDaConfiguracao = Processo().Declaracao();
        ConfiguracaoDeclarada configuracao = new(baseDaConfiguracao.Identidade, baseDaConfiguracao.Cronograma,
            baseDaConfiguracao.Avaliacao, baseDaConfiguracao.Vagas, lidas.Exigencias, baseDaConfiguracao.Coleta, baseDaConfiguracao.DivulgacaoETaxa);
        IEnumerable<FieldError> causas = ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, ComCatalogo)
            .Concat(ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(configuracao, ComCatalogo));
        PonteiroNoDocumento.Converter(causas, lidas.Origem).Select(c => c.Field).Should().Equal(
            "/documentosExigidos/exigencias/1/dadosComprovados/0", "/documentosExigidos/exigencias/2");
    }
}
