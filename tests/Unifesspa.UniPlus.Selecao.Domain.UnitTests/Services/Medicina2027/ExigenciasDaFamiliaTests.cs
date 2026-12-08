namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.Medicina2027;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Serializacao;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static RegrasDeComprovacaoDeTeste;

public sealed class ExigenciasDaFamiliaTests
{
    private const string Familia = "COMPOSICAO_FAMILIAR";

    [Fact]
    public void Avaliar_DoisFilhosComIdadesDiferentes_AplicaAsCondicoesDoEditalPorPessoa()
    {
        using JsonDocument modelo = LerModelo();
        DocumentoExigido[] documentos = [.. modelo.RootElement.EnumerateObject().Select(Documento)];
        RegraDeComprovacao[] regras = [.. documentos.Select((d, i) => RegraDeComprovacao.CriarRegraDeDocumento(d, i, grupoDoFormularioParaRepeticao: Familia).Value!)];
        Dictionary<string, DadoResolvido> modalidade = ModalidadeLbEp();
        ResultadoDaComprovacao resultado = Resolver(Regras(regras), modalidade, ocorrencias: FamiliaAvaliada()).Value!;
        DocumentosPendentes(resultado, documentos, "adulto").Should().BeEquivalentTo("DECLARACAO_IRPF", "CARTEIRA_TRABALHO", "CNIS", "EXTRATO_BANCARIO_PF");
        DocumentosPendentes(resultado, documentos, "menor").Should().Equal("CERTIDAO_NASCIMENTO");
    }

    [Fact]
    public void Avaliar_CertidaoPedidaParaFilho_NaoPedeParaEnteado() =>
        PendenciasPara("FILHO", "ENTEADO").Should().BeEmpty();

    [Fact]
    public void Avaliar_CertidaoPedidaParaFilhoOuEnteado_PedeParaEnteadoMenor()
    {
        using JsonDocument modelo = LerModelo();
        DocumentoExigido documento = Documento(modelo.RootElement.EnumerateObject().Single(p => p.Name == "CERTIDAO_NASCIMENTO"));
        Dictionary<string, DadoResolvido> modalidade = ModalidadeLbEp();
        ResultadoDaComprovacao resultado = ResolverDocumento(documento, modalidade, "ENTEADO");
        DocumentosPendentes(resultado, [documento], "menor").Should().Equal("CERTIDAO_NASCIMENTO");
    }

    [Fact]
    public void Avaliar_DocumentoDeEnteado_NaoPedeParaFilho() =>
        PendenciasPara("ENTEADO", "FILHO").Should().BeEmpty();

    [Fact]
    public void Avaliar_MenorSobGuarda_PedeDocumentoJudicial() =>
        PendenciasPara("MENOR_SOB_GUARDA", "MENOR_SOB_GUARDA").Should().Equal("DOCUMENTO");

    private static Dictionary<string, DadoResolvido> ModalidadeLbEp() =>
        new(StringComparer.Ordinal) { ["MODALIDADE_CONVOCACAO"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("LB_EP")) };

    private static JsonDocument LerModelo() =>
        JsonDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Services/Medicina2027/condicoes-documentais.json")));

    private static ResultadoDaComprovacao ResolverDocumento(DocumentoExigido documento, Dictionary<string, DadoResolvido> dados, string parentesco)
    {
        RegraDeComprovacao regra = RegraDeComprovacao.CriarRegraDeDocumento(documento, 0, grupoDoFormularioParaRepeticao: Familia).Value!;
        return Resolver(Regras(regra), dados, ocorrencias: FamiliaAvaliada(parentesco)).Value!;
    }

    private static string[] PendenciasPara(string valores, string parentesco)
    {
        const string operador = "IGUAL";
        string json = JsonSerializer.Serialize(new { DOCUMENTO = new[] { new[] { new { codigoDoDado = CandidatoComoMembro.DadoParentesco, operador, valor = valores } } } });
        using JsonDocument modelo = JsonDocument.Parse(json);
        DocumentoExigido documento = Documento(modelo.RootElement.EnumerateObject().Single());
        ResultadoDaComprovacao resultado = ResolverDocumento(documento, new Dictionary<string, DadoResolvido>(), parentesco);
        return DocumentosPendentes(resultado, [documento], "menor").ToArray();
    }

    private static IEnumerable<string> DocumentosPendentes(ResultadoDaComprovacao resultado, DocumentoExigido[] documentos, string pessoa) =>
        resultado.SituacoesDeExigenciaPorOcorrencia.Where(s => s.OcorrenciaId == pessoa && s.Situacao == StatusResolucaoExigencia.PendenteDeComprovacao)
            .Select(s => documentos.Single(d => d.Id == s.DocumentoExigidoId).TipoDocumentoCodigo);

    private static DocumentoExigido Documento(JsonProperty exigencia)
    {
        PredicadoDnf regra = PredicadoDnfJson.DeJson(exigencia.Value).Value!;
        CondicaoGatilho[] condicoes = [.. regra.Clausulas.SelectMany((clausula, i) => clausula.Condicoes.Select(c => CondicaoGatilho.Criar(i, c.Dado, c.Operador, c.Valor).Value!))];
        return new DocumentoExigidoBuilder().ComTipo(new(Guid.CreateVersion7(), exigencia.Name, exigencia.Name, "RENDA", ProtecaoDoDocumentoDeTeste.Pessoal))
            .NaFase(FaseId, PapelDoFormularioDeTeste.Habilitacao).ComAplicabilidade(new(Aplicabilidade.Condicional, condicoes)).Construir();
    }

    private static Dictionary<string, IReadOnlyList<OcorrenciaDoGrupo>> FamiliaAvaliada(string parentesco = "FILHO")
    {
        OcorrenciaRespondida[] filhos = [Filho("adulto", "2009-01-28"), Filho("menor", "2009-01-30", parentesco)];
        DefinicaoItem[] campos = [.. filhos[0].Respostas.Keys.Select(static c => new DefinicaoItem(c, null, Obrigatoriedade.Sempre, []))];
        DefinicaoGrupo grupo = new(Familia, null, Obrigatoriedade.Sempre, 1, null, campos, false);
        DefinicaoFormulario formulario = new([new DefinicaoPagina("RENDA", null, [], [grupo])], [], []);
        EntradaAvaliacaoFormulario entrada = EntradaAvaliacaoFormulario.SoComRespostas(new Dictionary<string, JsonElement>()) with
        {
            RespostasDosGrupos = new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> { [Familia] = filhos },
            Referencias = new Dictionary<string, DateOnly> { [IdadeDoMembro.Maioridade] = new(2027, 1, 29) },
        };
        AvaliacaoGrupo avaliado = AvaliadorFormulario.Avaliar(formulario, entrada).Grupos.Single();
        return OcorrenciasDe(Familia, [.. avaliado.Ocorrencias.Select(static o => new OcorrenciaDoGrupo(o.Id, o.Dados))]);
    }

    private static OcorrenciaRespondida Filho(string id, string nascimento, string parentesco = "FILHO") => new(id, new Dictionary<string, JsonElement>(StringComparer.Ordinal)
    {
        [IdadeDoMembro.Nascimento] = JsonSerializer.SerializeToElement(nascimento),
        [CandidatoComoMembro.DadoParentesco] = JsonSerializer.SerializeToElement(parentesco),
        ["DECLARA_IRPF_MEMBRO_FAMILIA"] = JsonSerializer.SerializeToElement(true),
        ["CATEGORIA_RENDA_MEMBRO_FAMILIA"] = JsonSerializer.SerializeToElement(new[] { "ASSALARIADO" }),
    });
}
