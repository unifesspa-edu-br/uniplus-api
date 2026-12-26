namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma versão do recurso, com o conteúdo completo daquele envio. É também o comprovante: o código de verificação prova que a versão
/// não mudou.
/// </summary>
/// <remarks>
/// O conteúdo só existe em claro na memória: o repositório o cifra ao gravar e o devolve ao ler. O código de verificação cobre os
/// códigos dos dados respondidos, nunca os valores, porque um valor de poucas opções seria descoberto por tentativa; os valores são
/// cobertos pelo HMAC que prende o conteúdo cifrado a esta versão. Os documentos entram inteiros: o arquivo, o documento pedido e o
/// SHA-256 não revelam o que a pessoa escreveu.
/// </remarks>
public sealed class VersaoDoRecurso : IForensicEntity
{
    private ConteudoDoRecurso? _conteudo;

    private VersaoDoRecurso() { }

    public Guid Id { get; private init; }

    public Guid RecursoId { get; private init; }

    /// <summary>A posição da versão no recurso, a partir de 1; vale a de maior número.</summary>
    public int Numero { get; private init; }

    public DateTimeOffset ApresentadaEm { get; private init; }

    /// <summary>O SHA-256 do que identifica a versão, mostrado no comprovante como código de verificação.</summary>
    public string HashIntegridade { get; private init; } = string.Empty;

    /// <summary>A marca desta versão, que quem altera devolve no <c>If-Match</c>.</summary>
    public string ETag => $"\"{Numero}\"";

    public byte[] ConteudoCifrado { get; private set; } = [];

    public byte[] ConteudoHmac { get; private set; } = [];

    /// <exception cref="InvalidOperationException">A versão foi lida do banco sem decifrar o conteúdo.</exception>
    public ConteudoDoRecurso Conteudo => _conteudo
        ?? throw new InvalidOperationException($"O conteúdo da versão {Id} do recurso não foi decifrado.");

    public static VersaoDoRecurso Nova(
        RecursoApresentado recurso, string numeroDaInscricao, int numero, ConteudoDoRecurso conteudo, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(recurso);
        ArgumentException.ThrowIfNullOrWhiteSpace(numeroDaInscricao);
        ArgumentNullException.ThrowIfNull(conteudo);

        return new()
        {
            Id = Guid.CreateVersion7(agora),
            RecursoId = recurso.Id,
            Numero = numero,
            ApresentadaEm = agora.ToUniversalTime(),
            HashIntegridade = Hash(recurso, numeroDaInscricao, numero, agora, conteudo),
            _conteudo = conteudo,
        };
    }

    /// <summary>Guarda o conteúdo cifrado e o HMAC que o prende a esta versão; só o repositório, ao gravar, chama.</summary>
    public void GuardarCifrado(byte[] cifrado, byte[] hmac)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentNullException.ThrowIfNull(hmac);
        ConteudoCifrado = cifrado;
        ConteudoHmac = hmac;
    }

    /// <summary>Devolve o conteúdo decifrado; só o repositório, ao ler, chama.</summary>
    public void Restaurar(ConteudoDoRecurso conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        _conteudo = conteudo;
    }

    internal bool IntegridadeConfere(RecursoApresentado recurso, string numeroDaInscricao) => string.Equals(
        HashIntegridade, Hash(recurso, numeroDaInscricao, Numero, ApresentadaEm, Conteudo), StringComparison.Ordinal);

    private static string Hash(
        RecursoApresentado recurso, string numeroDaInscricao, int numero, DateTimeOffset instante, ConteudoDoRecurso conteudo) =>
        HashCanonicalComputer.ComputeSha256Hex(HashCanonicalComputer.ComputeSnapshotBytes(new JsonObject
        {
            ["numeroInscricao"] = numeroDaInscricao,
            ["prazoDeRecursoId"] = recurso.PrazoDeRecursoId.ToString(),
            ["versao"] = numero,
            ["instante"] = HashCanonicalComputer.SerializeInstantCanonical(instante),
            ["decisoes"] = new JsonArray([.. recurso.DecisoesNaVersao(numero).Select(Decisao)]),
            ["aceites"] = JsonSerializer.SerializeToNode(conteudo.Aceites, HashCanonicalComputer.CanonicalOptions),
            ["respondidos"] = Codigos(conteudo.Respostas),
            ["grupos"] = new JsonObject(conteudo.Grupos.OrderBy(static g => g.Key, StringComparer.Ordinal).Select(static g =>
                KeyValuePair.Create<string, JsonNode?>(g.Key, new JsonArray([.. g.Value.Select(static o => Codigos(o.Respostas))])))),
            ["documentos"] = new JsonArray([.. conteudo.Documentos.Select(Documento)]),
        }));

    private static JsonObject Decisao(DecisaoContestada decisao) => new()
    {
        ["tipoFaseOrigemId"] = decisao.Lugar.TipoFaseOrigemId?.ToString(),
        ["etapaProcessoId"] = decisao.Lugar.EtapaProcessoId?.ToString(),
        ["tipoDeDecisao"] = decisao.TipoDeDecisao.Codigo(),
        ["tipoDoAlvo"] = decisao.Alvo?.Tipo.Codigo(),
        ["alvo"] = decisao.Alvo?.Valor,
        ["chamadaId"] = decisao.ChamadaId?.ToString(),
    };

    private static JsonObject Documento(DocumentoNoRecurso documento) => new()
    {
        ["arquivoId"] = documento.ArquivoId.ToString(),
        ["exigenciaId"] = documento.ExigenciaId.ToString(),
        ["ocorrenciaId"] = documento.OcorrenciaId,
        ["nome"] = documento.NomeDoDocumento,
        ["sha256"] = documento.HashSha256,
    };

    private static JsonArray Codigos(IReadOnlyDictionary<string, JsonElement> respostas) =>
        new([.. respostas.Keys.Order(StringComparer.Ordinal).Select(static codigo => JsonValue.Create(codigo))]);
}
