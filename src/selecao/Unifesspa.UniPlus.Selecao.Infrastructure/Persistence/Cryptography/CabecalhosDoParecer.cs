namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>O que o conteúdo cifrado leva além do texto, a começar pelo identificador do registro a que pertence.</summary>
internal interface ICabecalhoCifrado
{
    Guid Id { get; }
}

// Os itens do edital têm valor padrão porque o conteúdo gravado sem eles continua a ser lido.
internal sealed record CabecalhoDoParecer(
    Guid Id, bool Deferida, Guid? MotivoId, IReadOnlyList<string>? ItensDoEdital = null) : ICabecalhoCifrado;

internal sealed record CabecalhoDoItem(
    Guid Id, ResultadoDoItemDoParecer Resultado, Guid? MotivoId, IReadOnlyList<string> ItensDoEdital, ArquivosAnalisados Arquivos,
    string DataDeEmissao, string DataDeVencimento)
    : ICabecalhoCifrado;

/// <summary>
/// A data como vai no cabeçalho, sempre com dez caracteres.
/// </summary>
internal static class DataGravada
{
    private const string Formato = "yyyy-MM-dd";
    private const string SemData = "0000-00-00";

    internal static string De(DateOnly? data) => data?.ToString(Formato, CultureInfo.InvariantCulture) ?? SemData;

    internal static DateOnly? Ler(string gravada)
    {
        if (gravada == SemData)
        {
            return null;
        }

        return DateOnly.TryParseExact(gravada, Formato, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly data)
            ? data
            : throw new InvalidOperationException("O conteúdo cifrado tem uma data que não existe.");
    }
}

// A escolha lida tem valor padrão porque o conteúdo gravado sem ela continua a ser lido.
internal sealed record CabecalhoDasMarcacoes(
    Guid Id, IReadOnlyList<MarcacaoGravada> Marcacoes, Guid? EscolhaDaListaId = null) : ICabecalhoCifrado;

// A resposta vai como o número do enum, de um algarismo qualquer que seja ela.
internal sealed record MarcacaoGravada(string Chave, int Resposta)
{
    internal static MarcacaoGravada De(MarcacaoConferida marcacao) => new(marcacao.Chave, (int)marcacao.Resposta);

    internal MarcacaoConferida Ler() => Enum.IsDefined((RespostaDaConferencia)Resposta)
        ? new(Chave, (RespostaDaConferencia)Resposta)
        : throw new InvalidOperationException("O conteúdo cifrado tem uma resposta de conferência que não existe.");
}

internal sealed record CabecalhoDaDevolucao(Guid Id) : ICabecalhoCifrado;

// O sentido vai como o número do enum, de um algarismo qualquer que seja ele, para o tamanho não dizer como a pessoa votou.
internal sealed record CabecalhoDoVoto(Guid Id, int Sentido) : ICabecalhoCifrado;

// Sem maioria, o resultado é nulo; o bloco esconde a diferença de tamanho.
internal sealed record CabecalhoDaVotacao(Guid Id, ResultadoGravado? Resultado) : ICabecalhoCifrado;

internal sealed record ResultadoGravado(int Sentido, int Forma, int Favoraveis, int Desfavoraveis)
{
    internal static ResultadoGravado De(ResultadoDaVotacao resultado) =>
        new((int)resultado.Apuracao.Sentido, (int)resultado.Forma, resultado.Apuracao.Favoraveis, resultado.Apuracao.Desfavoraveis);

    internal ResultadoDaVotacao Ler() => Enum.IsDefined((SentidoDoMotivo)Sentido) && Enum.IsDefined((FormaDoResultado)Forma)
        ? new(new((SentidoDoMotivo)Sentido, Favoraveis, Desfavoraveis), (FormaDoResultado)Forma)
        : throw new InvalidOperationException("O conteúdo cifrado tem um resultado de votação que não existe.");
}

/// <summary>Escreve e lê o cabeçalho em JSON. Mudar o nome de uma propriedade impede ler o que já está gravado.</summary>
internal static class JsonDoCabecalho
{
    // Sem o escape de acentos, um caractere ocupa no máximo três bytes no conteúdo cifrado.
    private static readonly JsonSerializerOptions Opcoes = OpcoesJsonDeDocumento.Criar(new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    });

    internal static byte[] Escrever<TCabecalho>(TCabecalho cabecalho)
        where TCabecalho : class, ICabecalhoCifrado => JsonSerializer.SerializeToUtf8Bytes(cabecalho, Opcoes);

    internal static TCabecalho Ler<TCabecalho>(byte[] json)
        where TCabecalho : class, ICabecalhoCifrado =>
        ObjetoDeValorGravado.DesserializarDocumentoNaoNulo(() => JsonSerializer.Deserialize<TCabecalho>(json, Opcoes), typeof(TCabecalho).Name);
}
