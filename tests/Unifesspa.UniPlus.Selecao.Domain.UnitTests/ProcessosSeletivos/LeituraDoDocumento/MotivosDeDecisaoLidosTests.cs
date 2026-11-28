namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

/// <summary>
/// Os motivos de decisão do documento são lidos como declarações e conferidos sem recusar o rascunho: a chave de fase ou de etapa que
/// o documento não declara, o motivo que o catálogo não conhece e o motivo repetido viram avisos que
/// apontam o item pela posição que ele tinha na lista enviada, sem repetir texto digitado.
/// </summary>
public sealed class MotivosDeDecisaoLidosTests
{
    private const string Tipo = "ISENCAO_DA_TAXA";
    private const string Codigo = "DOCUMENTO_LEGIVEL";
    private const string Outro = "RENDA_COMPROVADA";

    private static readonly IReadOnlyDictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado> Catalogo =
        new Dictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado>
        {
            [(Tipo, Codigo)] = new(Guid.CreateVersion7(), TipoMotivoDeDecisao.IsencaoDaTaxa, Codigo, "Descrição de teste", "CADUNICO", SentidoDoMotivo.Favoravel, true),
            [(Tipo, Outro)] = new(Guid.CreateVersion7(), TipoMotivoDeDecisao.IsencaoDaTaxa, Outro, "Outra descrição de teste", "CADUNICO", SentidoDoMotivo.Desfavoravel, false),
        };

    private static MotivoNoDocumento NaFase(int posicao, string chave = "inscricao", string? codigo = Codigo, string? tipo = Tipo) =>
        new(posicao, chave, null, tipo, codigo, null);

    private static MotivoNoDocumento NaEtapa(int posicao, string chave = "prova_objetiva", string? codigo = Codigo) =>
        new(posicao, null, chave, Tipo, codigo, "Justificativa digitada");

    private static DeclaracoesDoDocumento Documento(params MotivoNoDocumento[] motivos) =>
        new(new IdentificacaoNoDocumento(null, null, null, null, null, null, null), [Fase(0, "inscricao")])
        {
            Etapas = [Etapa(0, "prova_objetiva")],
            MotivosDeDecisao = motivos,
        };

    private static (string? Ponteiro, string Codigo)[] Avisos(params MotivoNoDocumento[] motivos) =>
        [.. MotivosDeDecisaoLidos.Ler(Documento(motivos), Catalogo).Avisos.Select(static aviso => (aviso.Field, aviso.Error.Code))];

    [Fact(DisplayName = "O motivo na fase e o motivo na etapa, com o catálogo conhecendo os dois, não têm aviso")]
    public void MotivosConformes_NaoTemAviso() =>
        Avisos(NaFase(0), NaEtapa(1)).Should().BeEmpty();

    [Fact(DisplayName = "O documento sem motivo não tem aviso")]
    public void SemMotivos_NaoTemAviso() => Avisos().Should().BeEmpty();

    [Fact(DisplayName = "A chave de fase que o documento não declara é apontada no campo da chave da fase")]
    public void ChaveDeFaseInexistente_ApontaOCampoDaChave() =>
        Avisos(NaFase(0, "fase_inexistente")).Should().Equal(("/motivosDeDecisao/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));

    [Fact(DisplayName = "A chave de etapa que o documento não declara é apontada no campo da chave da etapa")]
    public void ChaveDeEtapaInexistente_ApontaOCampoDaChave() =>
        Avisos(NaFase(0), NaEtapa(1, "etapa_inexistente")).Should().Equal(("/motivosDeDecisao/1/etapaChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));

    [Fact(DisplayName = "A chave de fase não vale como chave de etapa, e a de etapa não vale como de fase")]
    public void ChaveDeFaseNaoEChaveDeEtapa() =>
        Avisos(NaFase(0, "prova_objetiva"), NaEtapa(1, "inscricao")).Should().Equal(
            ("/motivosDeDecisao/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/motivosDeDecisao/1/etapaChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));

    [Fact(DisplayName = "O código que o catálogo não conhece é aviso no campo do código")]
    public void CodigoForaDoCatalogo_ApontaOCampoDoCodigo() =>
        Avisos(NaFase(0, codigo: "CODIGO_DESCONHECIDO")).Should().Equal(("/motivosDeDecisao/0/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado));

    [Fact(DisplayName = "O motivo desativado no catálogo não é aviso da leitura: quem confere a escolha o recusa")]
    public void MotivoDesativado_NaoEAvisoDaLeitura() =>
        Avisos(NaFase(0, codigo: Outro)).Should().BeEmpty();

    [Fact(DisplayName = "O código que existe, mas em outro tipo de decisão, é aviso no campo do código")]
    public void CodigoDeOutroTipo_ApontaOCampoDoCodigo() =>
        Avisos(NaFase(0, tipo: "ANALISE_DOCUMENTAL")).Should().Equal(("/motivosDeDecisao/0/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado));

    [Fact(DisplayName = "O motivo repetido no mesmo lugar e tipo é aviso na segunda ocorrência, e a primeira não é descartada")]
    public void MotivoRepetido_ApontaASegundaOcorrencia() =>
        Avisos(NaFase(0), NaFase(1)).Should().Equal(("/motivosDeDecisao/1", MotivoDeDecisaoErrorCodes.JaEscolhido));

    [Fact(DisplayName = "O mesmo motivo em outro lugar, ou outro motivo no mesmo lugar, não é repetição")]
    public void MesmoMotivoEmOutroLugar_NaoERepeticao() =>
        Avisos(NaFase(0), NaEtapa(1), NaFase(2, codigo: Outro)).Should().BeEmpty();

    [Fact(DisplayName = "A posição do aviso é a da lista enviada, mesmo quando as declarações chegam fora de ordem")]
    public void Posicao_EADaListaEnviada() =>
        Avisos(NaFase(2, codigo: "CODIGO_DESCONHECIDO"), NaFase(0), NaFase(1)).Should().Equal(
            ("/motivosDeDecisao/1", MotivoDeDecisaoErrorCodes.JaEscolhido),
            ("/motivosDeDecisao/2/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado));

    [Fact(DisplayName = "As causas independentes de um mesmo item voltam juntas: a chave, o código e a repetição")]
    public void CausasDeUmItem_VoltamJuntas() =>
        Avisos(NaFase(0, "fase_inexistente", "CODIGO_DESCONHECIDO"), NaFase(1, "fase_inexistente", "CODIGO_DESCONHECIDO")).Should().Equal(
            ("/motivosDeDecisao/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/motivosDeDecisao/0/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado),
            ("/motivosDeDecisao/1/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/motivosDeDecisao/1/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado),
            ("/motivosDeDecisao/1", MotivoDeDecisaoErrorCodes.JaEscolhido));

    [Fact(DisplayName = "O motivo sem tipo de decisão ou sem código não consulta o catálogo e não tem aviso de código nem de repetição")]
    public void MotivoSemTipoOuSemCodigo_NaoTemAvisoDeCatalogo() =>
        Avisos(NaFase(0, codigo: null), NaFase(1, codigo: null), NaFase(2, tipo: null)).Should().BeEmpty();

    [Fact(DisplayName = "Nenhuma mensagem repete a chave, o código nem a justificativa digitados")]
    public void Mensagens_NaoRepetemTextoDigitado()
    {
        MotivoNoDocumento motivo = new(0, "chave_digitada", null, "TIPO_DIGITADO", "CODIGO_DIGITADO", "Justificativa digitada");

        string[] mensagens = [.. MotivosDeDecisaoLidos.Ler(Documento(motivo, motivo with { PosicaoNoDocumento = 1 }), Catalogo).Avisos.Select(static aviso => aviso.Error.Message)];

        mensagens.Should().HaveCount(5);
        mensagens.Should().AllSatisfy(static mensagem => mensagem.Should().NotContainAny("chave_digitada", "TIPO_DIGITADO", "CODIGO_DIGITADO", "Justificativa digitada"));
    }
}
