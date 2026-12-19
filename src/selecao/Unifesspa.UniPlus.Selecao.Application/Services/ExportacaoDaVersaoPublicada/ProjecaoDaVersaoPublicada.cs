namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ProjecaoDaVersaoPublicada(IEsquemaDoDocumentoDaConfiguracao esquema, ILogger<ProjecaoDaVersaoPublicada> logger) : IProjecaoDaVersaoPublicada
{
    private static readonly (string Nome, Func<JsonObject, FormaDoNo, ChavesDoDocumentoCongelado, JsonNode?> Projetar)[] Partes =
    [
        ("cronograma", ProjecaoDeCronograma.Projetar),
        ("etapas", ProjecaoDeEtapas.Projetar),
        ("documentosExigidos", ProjecaoDeDocumentosExigidos.Projetar),
        ("formularios", ProjecaoDeFormularios.Projetar),
        ("motivosDeDecisao", ProjecaoDeMotivosDeDecisao.Projetar),
        ("identificacao", ProjecaoDeIdentificacao.Projetar),
        ("coleta", ProjecaoDeColeta.Projetar),
        ("opcoesDeCurso", ProjecaoDeOpcoesDeCurso.Projetar),
        ("distribuicaoVagas", ProjecaoDeDistribuicaoVagas.Projetar),
        ("ordemDeRemanejamento", ProjecaoDeCascataRemanejamento.Projetar),
        ("preenchimentoDasVagas", ProjecaoDoPreenchimentoDasVagas.Projetar),
        ("taxaDeInscricao", ProjecaoDeTaxaDeInscricao.Projetar),
        ("divulgacao", ProjecaoDeDivulgacao.Projetar),
        ("tiposDeAto", ProjecaoDeTiposDeAto.Projetar),
        ("classificacao", ProjecaoDeClassificacao.Projetar),
        ("atendimento", ProjecaoDeAtendimento.Projetar),
        ("fada", ProjecaoDeFada.Projetar),
        ("provaPresencial", ProjecaoDeProvaPresencial.Projetar),
        ("importacao", ProjecaoDeImportacaoDoResultado.Projetar),
        ("cadastroDeReserva", ProjecaoDeCadastroDeReserva.Projetar),
        ("manifestacaoDeInteresse", ProjecaoDeManifestacaoDeInteresse.Projetar),
    ];

    public Result<JsonObject> Projetar(VersaoPublicada versao)
    {
        ArgumentNullException.ThrowIfNull(versao);
        try
        {
            return Result<JsonObject>.Success(ProjetarDocumento(versao));
        }
        catch (DocumentoCongeladoIlegivelException erro)
        {
            return Result<JsonObject>.Failure(RecusaDaVersaoPublicadaIlegivel.De(
                logger, versao.ProcessoSeletivoId, versao.Numero, ErrosCodecEnvelope.EnvelopeMalformado, erro.Referencia, erro.Caminho));
        }
    }

    private JsonObject ProjetarDocumento(VersaoPublicada versao)
    {
        JsonObject congelado = JsonNode.Parse(versao.Conteudo) as JsonObject
            ?? throw new DocumentoCongeladoIlegivelException("documento", "$");
        ChavesDoDocumentoCongelado chaves = new(congelado);
        JsonObject documento = CriarRaiz(versao);
        foreach ((string nome, Func<JsonObject, FormaDoNo, ChavesDoDocumentoCongelado, JsonNode?> projetar) in Partes)
        {
            if (projetar(congelado, esquema.Forma.Propriedades[nome], chaves) is { } parte)
            {
                documento[nome] = parte;
            }
        }
        RetiradaDosVazios.Retirar(NosDeclaradosNoEsquema.Listar(documento, esquema.Forma));
        return documento;
    }

    private static JsonObject CriarRaiz(VersaoPublicada versao) => new()
    {
        ["formato"] = "uniplus.selecao.configuracao",
        ["versaoFormato"] = 1,
        ["id"] = versao.ProcessoSeletivoId.ToString(),
        ["versao"] = versao.Numero,
        ["publicadoEm"] = HashCanonicalComputer.SerializeInstantCanonical(versao.PublicadaEm),
    };
}
