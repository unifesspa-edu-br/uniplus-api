namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text;
using System.Text.Json;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// O valor de uma resposta como a linha o guarda: na coluna do tipo do dado ou, quando a definição manda cifrar, no JSON cifrado
/// com a chave da categoria do dado. A cifra é assíncrona e acontece na fronteira do repositório (ADR-0121).
/// </summary>
public sealed class ValorGravadoDaResposta
{
    private static readonly Dictionary<TipoDoValorDeResposta, Action<RespostaDaInscricaoRecord, JsonElement>> GravadoresPorTipo = new()
    {
        [TipoDoValorDeResposta.SimOuNao] = static (linha, valor) => linha.ValorSimOuNao = valor.GetBoolean(),
        [TipoDoValorDeResposta.Numero] = static (linha, valor) => linha.ValorNumero = valor.GetDecimal(),
        [TipoDoValorDeResposta.Opcao] = static (linha, valor) => linha.ValorCodigo = valor.GetString(),
        [TipoDoValorDeResposta.Texto] = static (linha, valor) => linha.ValorTexto = valor.GetString(),
        [TipoDoValorDeResposta.Data] = static (linha, valor) => linha.ValorData = DiaDaResposta(valor),
    };

    private readonly IUniPlusEncryptionService _encryption;
    private readonly RespostasCifradasLidas _cifrasLidas;
    private readonly Dictionary<RespostaDaInscricaoRecord, JsonElement> _decifradas = new(ReferenceEqualityComparer.Instance);

    private static DateOnly DiaDaResposta(JsonElement valor) =>
        DiaDoCalendario.Ler(valor) ?? throw new InvalidOperationException("A resposta do tipo data não está no formato de dia esperado.");

    public ValorGravadoDaResposta(IUniPlusEncryptionService encryption, RespostasCifradasLidas cifrasLidas)
    {
        ArgumentNullException.ThrowIfNull(encryption);

        ArgumentNullException.ThrowIfNull(cifrasLidas);
        _encryption = encryption;
        _cifrasLidas = cifrasLidas;
    }

    internal async Task<JsonElement> LerAsync(RespostaDaInscricaoRecord linha, CancellationToken cancellationToken, (string Grupo, string Membro)? ocorrencia = null)
    {
        JsonElement valor = _decifradas.Remove(linha, out JsonElement decifrada)
            ? decifrada : await LerValorAsync(linha, cancellationToken).ConfigureAwait(false);
        if (linha.ValorCifrado is { } cifrado)
        {
            _cifrasLidas.Guardar(linha, ocorrencia, valor, cifrado);
        }

        return valor;
    }

    /// <summary>
    /// Decifra em paralelo as respostas cifradas, para quem vai ler muitas inscrições: a leitura de cada uma depois usa
    /// o valor uma vez e o descarta.
    /// </summary>
    internal async Task DecifrarAntecipadamenteAsync(IEnumerable<RespostaDaInscricaoRecord> linhas, CancellationToken cancellationToken)
    {
        RespostaDaInscricaoRecord[] cifradas = [.. linhas.Where(static linha => linha.ValorCifrado is not null)];
        JsonElement[] valores = await DecifradorEmParalelo.DecifrarAsync(cifradas, LerValorAsync, cancellationToken).ConfigureAwait(false);
        foreach ((RespostaDaInscricaoRecord linha, JsonElement valor) in cifradas.Zip(valores)) _decifradas[linha] = valor;
    }

    internal async Task<JsonElement> LerValorAsync(RespostaDaInscricaoRecord linha, CancellationToken cancellationToken) =>
        linha.ValorCifrado is { } cifrado
            ? await DecifrarDoDadoAsync(linha.DadoCodigo, cifrado, cancellationToken).ConfigureAwait(false)
            : LerDaColuna(linha);

    internal async Task GravarAsync(
        RespostaDaInscricaoRecord linha,
        JsonElement valor,
        DefinicaoDaResposta definicao,
        (string Codigo, string? Rotulo)? municipio,
        CancellationToken cancellationToken,
        (string Grupo, string Membro)? ocorrencia = null)
    {
        if (definicao.Cifrada)
        {
            linha.ValorCifrado = await CifrarOuReaproveitarAsync(linha, valor, ocorrencia, cancellationToken).ConfigureAwait(false);
            return;
        }

        GravarNaColuna(linha, valor, definicao.Tipo, municipio);
    }

    private async Task<byte[]> CifrarOuReaproveitarAsync(
        RespostaDaInscricaoRecord linha, JsonElement valor, (string Grupo, string Membro)? ocorrencia, CancellationToken cancellationToken)
    {
        if (_cifrasLidas.TentarReaproveitar(linha, ocorrencia, valor, out byte[]? cifra))
        {
            return cifra!;
        }

        return await _encryption.EncryptAsync(ChaveDeCifraDoDado(linha.DadoCodigo), Encoding.UTF8.GetBytes(valor.GetRawText()), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>O valor decifrado com a chave da categoria do dado; a autorização de quem pode ler é de quem chama.</summary>
    internal Task<JsonElement> DecifrarDoDadoAsync(string dadoCodigo, byte[] cifrado, CancellationToken cancellationToken) =>
        DecifrarAsync(ChaveDeCifraDoDado(dadoCodigo), cifrado, cancellationToken);

    /// <summary>O valor decifrado com a chave da categoria informada; a autorização de quem pode ler é de quem chama.</summary>
    /// <param name="nomeDoValor">O nome que a falha de leitura cita no lugar do conteúdo.</param>
    internal async Task<JsonElement> DecifrarAsync(
        string chave, byte[] cifrado, CancellationToken cancellationToken, string nomeDoValor = nameof(RespostaDaInscricaoRecord.ValorCifrado))
    {
        byte[] plano = await _encryption.DecryptAsync(chave, cifrado, cancellationToken).ConfigureAwait(false);

        return ObjetoDeValorGravado.DesserializarDocumento(() => JsonSerializer.Deserialize<JsonElement>(plano), nomeDoValor);
    }

    /// <summary>Leva o valor que a linha guarda — coluna e cifra — para a linha que a substitui na mesma chave natural.</summary>
    internal static void CopiarConteudo(RespostaDaInscricaoRecord de, RespostaDaInscricaoRecord para)
    {
        para.PreenchimentoId = de.PreenchimentoId;
        para.DataDeReferencia = de.DataDeReferencia;
        para.Origem = de.Origem;
        para.Tipo = de.Tipo;
        para.ValorSimOuNao = de.ValorSimOuNao;
        para.ValorNumero = de.ValorNumero;
        para.ValorCodigo = de.ValorCodigo;
        para.ValorRotulo = de.ValorRotulo;
        para.ValorTexto = de.ValorTexto;
        para.ValorData = de.ValorData;
        para.ValorCifrado = de.ValorCifrado;
    }

    /// <summary>A chave da categoria da resposta cifrada: documento ou dado sensível de cifra individual.</summary>
    private static string ChaveDeCifraDoDado(string dadoCodigo) =>
        DefinicaoDaResposta.EhDadoComCifraIndividual(dadoCodigo) ? SelecaoEncryptionKeys.SensiveisAesGcm : SelecaoEncryptionKeys.IdentificadoresAesGcm;

    /// <summary>O valor que a linha não cifrada guarda na coluna do seu tipo.</summary>
    internal static JsonElement LerDaColuna(RespostaDaInscricaoRecord linha) =>
        linha.Tipo switch
        {
            TipoDoValorDeResposta.SimOuNao => JsonSerializer.SerializeToElement(linha.ValorSimOuNao!.Value),
            TipoDoValorDeResposta.Numero => JsonSerializer.SerializeToElement(linha.ValorNumero!.Value),
            TipoDoValorDeResposta.Opcao => JsonSerializer.SerializeToElement(linha.ValorCodigo!),
            TipoDoValorDeResposta.Municipio => linha.ValorRotulo is { } rotulo
                ? ValorDeMunicipio.Gravado(linha.ValorCodigo!, rotulo)
                : JsonSerializer.SerializeToElement(linha.ValorCodigo!),
            TipoDoValorDeResposta.Texto => JsonSerializer.SerializeToElement(linha.ValorTexto!),
            TipoDoValorDeResposta.Data => JsonSerializer.SerializeToElement(linha.ValorData!.Value),
            _ => throw new InvalidOperationException($"A resposta {linha.Id} tem um tipo sem coluna de valor ({linha.Tipo})."),
        };

    private static void GravarNaColuna(
        RespostaDaInscricaoRecord linha, JsonElement valor, TipoDoValorDeResposta tipo, (string Codigo, string? Rotulo)? municipio)
    {
        if (tipo == TipoDoValorDeResposta.Municipio)
        {
            (linha.ValorCodigo, linha.ValorRotulo) = municipio!.Value;
            return;
        }

        if (!GravadoresPorTipo.TryGetValue(tipo, out Action<RespostaDaInscricaoRecord, JsonElement>? gravar))
        {
            throw new InvalidOperationException($"O tipo {tipo} não tem coluna de valor.");
        }

        gravar(linha, valor);
    }
}
