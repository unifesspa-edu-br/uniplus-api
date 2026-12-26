namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

/// <summary>
/// Onde ficam as respostas do recurso e a relação dos documentos dele: só na versão, num conteúdo cifrado e preso a ela. É o único
/// lugar que os grava e os lê.
/// </summary>
internal sealed class ConteudoGuardadoDoRecurso(IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex)
{
    /// <summary>Entra no HMAC das versões já gravadas.</summary>
    private const string TipoDoRegistro = "versao_do_recurso";

    private static readonly JsonSerializerOptions OpcoesJson = OpcoesJsonDeDocumento.Criar(new());

    private readonly CifraPresaAoRegistro _cifra = new(encryption, blindIndex, TipoDoRegistro);

    public async Task GuardarAsync(VersaoDoRecurso versao, CancellationToken cancellationToken)
    {
        ConteudoDoRecurso conteudo = versao.Conteudo;
        byte[] plano = JsonSerializer.SerializeToUtf8Bytes(new Gravado(conteudo.Respostas, conteudo.Grupos, conteudo.Aceites, conteudo.Documentos), OpcoesJson);
        ConteudoCifradoDoRegistro cifrado = await _cifra.CifrarAsync(versao.Id, plano, cancellationToken).ConfigureAwait(false);
        versao.GuardarCifrado(cifrado.Cifrado, cifrado.Hmac);
    }

    /// <summary>Devolve à versão lida o conteúdo decifrado; lança exceção se ele não for desta versão.</summary>
    public async Task RestaurarAsync(VersaoDoRecurso versao, CancellationToken cancellationToken)
    {
        byte[] plano = await _cifra
            .DecifrarAsync(versao.Id, new ConteudoCifradoDoRegistro(versao.ConteudoCifrado, versao.ConteudoHmac), cancellationToken).ConfigureAwait(false);
        Gravado gravado = ObjetoDeValorGravado.DesserializarDocumentoNaoNulo(
            () => JsonSerializer.Deserialize<Gravado>(plano, OpcoesJson), nameof(VersaoDoRecurso.Conteudo));
        versao.Restaurar(ConteudoDoRecurso.Criar(gravado.Respostas, gravado.Grupos, gravado.Aceites).ComDocumentos(gravado.Documentos));
    }

    private sealed record Gravado(
        IReadOnlyDictionary<string, JsonElement> Respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos,
        IReadOnlyList<AceiteDeTermo> Aceites,
        IReadOnlyList<DocumentoNoRecurso> Documentos);
}
