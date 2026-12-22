namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Lê um arquivo de configuração, grava a versão publicada com o escritor real e devolve o que a exportação dela projeta: o
/// caminho inteiro entre o arquivo enviado e a versão com que a retificação o compara.
/// </summary>
internal static class PublicacaoDoDocumentoDeTeste
{
    internal const string NomeDoMunicipio = "Município de teste";
    private static readonly EsquemaDoDocumentoDaConfiguracao Esquema = new();
    internal static readonly ComparacaoComAVersaoBase Comparacao =
        new(new ProjecaoDaVersaoPublicada(Esquema, NullLogger<ProjecaoDaVersaoPublicada>.Instance), Esquema);

    internal static FormaDoNo Forma => Esquema.Forma;

    /// <summary>A configuração completa, com ao menos dois itens em cada lista que o arquivo pode escrever.</summary>
    internal static JsonObject Completo() => JsonNode.Parse(File.ReadAllText(
        Path.Join(AppContext.BaseDirectory, "Services", "Retificacao", "Dados", "configuracao-completa.json")))!.AsObject();

    /// <summary>A configuração de um processo que importa o resultado de outro sistema, com dois relatórios.</summary>
    internal static JsonObject ComImportacao()
    {
        JsonObject documento = JsonNode.Parse(File.ReadAllText(
            Path.Join(AppContext.BaseDirectory, "Contratos", "selecao-configuracao", "exemplos", "resultado-importado.json")))!.AsObject();
        documento["importacao"]!["relatorios"]!.AsArray().Add(new JsonObject { ["leiauteCodigo"] = "SEGUNDO_LEIAUTE", ["leiauteVersao"] = "v1" });
        return documento;
    }

    /// <summary>O que a leitura do arquivo recusa e o que o esquema não aceita nele.</summary>
    internal static IReadOnlyList<string> Recusas(JsonObject documento) =>
    [
        .. RecusasDoEsquema(documento),
        .. Ler(documento).Configuracao.Origem.PartesRecusadas.Select(static parte => $"{parte.Causa.Field}: {parte.Causa.Error.Message}"),
    ];

    internal static IEnumerable<string> RecusasDoEsquema(JsonObject documento) =>
        Esquema.Avaliar(documento).Select(static recusa => $"{recusa.Field}: {recusa.Error.Message}");

    /// <summary>As diferenças do arquivo contra a versão que ele mesmo criou.</summary>
    internal static IReadOnlyList<string> DiferencasContraAPropriaVersao(JsonObject documento) =>
        [.. Comparar(Publicar(documento), documento).Itens.Select(static item => $"{item.Ponteiro}: {item.Tipo}")];

    internal static ConfiguracaoLida Ler(JsonObject documento)
    {
        DeclaracoesDoDocumento declaracoes = DeclaracoesDoDocumentoLidas.De(documento);
        return ConfiguracaoLida.Ler(declaracoes, CadastrosDoDocumentoDeTeste.Para(declaracoes), numeroDaVersaoQueNasce: 1, limiteDeMunicipiosDeProva: 100);
    }

    /// <summary>As declarações que a publicação cobra do documento e ele não traz.</summary>
    internal static IReadOnlyList<string> PendenciasParaPublicar(JsonObject documento)
    {
        ConfiguracaoLida lida = Ler(documento);
        return [.. ChecklistDeConformidade.AvaliarConformidade(lida.Configuracao, CadastrosDeTeste.Para(Processo(lida)))
            .Where(static item => !item.Ok).Select(static item => item.Codigo)];
    }

    internal static VersaoConfiguracao Publicar(JsonObject documento) => PublicarComOProcesso(documento).Versao;

    internal static (ProcessoSeletivo Processo, VersaoConfiguracao Versao) PublicarComOProcesso(JsonObject documento)
    {
        ConfiguracaoLida lida = Ler(documento);
        ProcessoSeletivo processo = Processo(lida);
        SnapshotCanonico registro = new SnapshotPublicacaoCanonicalizer().Canonicalizar(new(
            processo, PublicacaoDeTeste.DadosDoEdital(), new string('a', 64), FusoInstitucional.ZoneId, null, null, DadosDoCatalogo(processo, documento))
        {
            OrdemDosFormularios = [.. DeclaracoesDoDocumentoLidas.De(documento).Formularios.Select(static formulario => CodigoDoFormulario.Criar(formulario.Codigo).Value!)],
            Configuracao = lida.Configuracao,
        });
        return (processo, VersaoConfiguracao.Abrir(
            processo.Id, new DocumentoCongelado(ComNomesDosMunicipios(registro.Bytes), registro.SchemaVersion, registro.AlgoritmoHash, new string('a', 64)), Guid.CreateVersion7(), "conta-de-teste", DateTimeOffset.UnixEpoch));
    }

    // A configuração completa cobre todas as listas, e não um edital publicável; a conferência dela não é o que se mede aqui.
    internal static void MarcarComoPublicado(ProcessoSeletivo processo, VersaoConfiguracao versao)
    {
        ProcessoSeletivo conforme = PublicacaoDeTeste.NovoProcessoConforme();
        DocumentoCongelado documento = new(EnvelopeCongeladoDeTeste.SemAnexos(), versao.SchemaVersion, versao.AlgoritmoHash, new string('a', 64));
        Result<VersaoConfiguracao> publicada = processo.Publicar(
            new CenarioDeCongelamento { Dados = PublicacaoDeTeste.DadosDoEdital(), Documento = documento }, conforme.Declaracao(), CadastrosDeTeste.Para(conforme));
        publicada.IsSuccess.Should().BeTrue(publicada.Error?.Message);
    }

    // O registro guarda o nome que o Geo deu a cada município de prova, e o leitor dele não aceita município sem nome.
    private static byte[] ComNomesDosMunicipios(byte[] registro)
    {
        JsonObject conteudo = JsonNode.Parse(registro)!.AsObject();
        foreach (JsonNode? municipio in conteudo["provaPresencial"]?["municipios"]?.AsArray() ?? [])
            municipio!["nome"] = NomeDoMunicipio;
        return PerfilCanonicoV1.Instancia.Serializar(conteudo);
    }

    internal static JsonObject Projetar(VersaoConfiguracao versao) => Comparacao.Projetar(versao);

    internal static AlteracoesDoDocumento Comparar(VersaoConfiguracao versao, JsonObject documento) => Comparacao.Comparar(versao, documento);

    private static ProcessoSeletivo Processo(ConfiguracaoLida lida) =>
        ProcessoSeletivo.NascerDoDocumentoDoRascunho(Guid.CreateVersion7(), CadastrosVivos.IdentidadeDe("CEPS"), lida.Configuracao);

    private static DadosDeCatalogoDaConfiguracaoPublicada DadosDoCatalogo(ProcessoSeletivo processo, JsonObject documento) => new(
        ValoresSelecionaveisCongelados: processo.DadosColetados.Concat(processo.GruposColetados.SelectMany(static grupo => grupo.Subitens)).DistinctBy(static dado => dado.DadoCodigo).ToDictionary(static dado => dado.DadoCodigo,
            static dado => dado.TipoDeCampo.EhEscolha() ? (IReadOnlyList<ValorDominioDeclaradoCongelado>?)[new("O1", "Opção um", 0)] : null, StringComparer.Ordinal),
        CalendarioDiasUteis: CenarioDasExigenciasNaRetificacao.CalendarioPublicado(),
        TiposDeAtoCongelados: CodigosCitadosNoDocumento.Em(DeclaracoesDoDocumentoLidas.De(documento)).TiposDeAto
            .ToDictionary(static codigo => codigo, static codigo => new TipoDeAtoCongelado(codigo, codigo, false, true, false), StringComparer.Ordinal));
}
