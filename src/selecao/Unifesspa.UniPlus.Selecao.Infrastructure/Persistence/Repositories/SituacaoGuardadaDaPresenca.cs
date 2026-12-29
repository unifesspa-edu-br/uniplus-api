namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

/// <summary>Cifra e restaura, em conjunto, a situação e o motivo de um registro de presença.</summary>
internal sealed class SituacaoGuardadaDaPresenca(IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex)
{
    private readonly CifraPresaAoRegistro _cifra = new(encryption, blindIndex, "presenca_na_sessao");

    internal async Task<ConteudoCifradoDoRegistro> GuardarAsync(
        Guid id, SituacaoDaPresenca situacao, Guid? motivoId, CancellationToken cancellationToken)
    {
        Conferir(situacao, motivoId);
        byte[] conteudo = JsonSerializer.SerializeToUtf8Bytes(new Gravado(situacao, motivoId));
        return await _cifra.CifrarAsync(id, conteudo, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<(SituacaoDaPresenca Situacao, Guid? MotivoId)> RestaurarAsync(
        Guid id, ConteudoCifradoDoRegistro cifrado, CancellationToken cancellationToken)
    {
        byte[] conteudo = await _cifra.DecifrarAsync(id, cifrado, cancellationToken).ConfigureAwait(false);
        Gravado gravado = JsonSerializer.Deserialize<Gravado>(conteudo) ?? throw new InvalidOperationException("Conteúdo da presença inválido.");
        Conferir(gravado.Situacao, gravado.MotivoId);
        return (gravado.Situacao, gravado.MotivoId);
    }

    internal async Task GuardarAsync(PresencaNaSessao presenca, CancellationToken cancellationToken)
    {
        ConteudoCifradoDoRegistro cifrado = await GuardarAsync(presenca.Id, presenca.Situacao, presenca.MotivoId, cancellationToken).ConfigureAwait(false);
        presenca.GuardarSituacaoCifrada(cifrado.Cifrado, cifrado.Hmac);
    }

    internal async Task RestaurarAsync(PresencaNaSessao presenca, CancellationToken cancellationToken)
    {
        (SituacaoDaPresenca situacao, Guid? motivoId) = await RestaurarAsync(presenca.Id,
            new ConteudoCifradoDoRegistro(presenca.SituacaoCifrada, presenca.SituacaoHmac), cancellationToken).ConfigureAwait(false);
        presenca.RestaurarSituacao(situacao, motivoId);
    }

    private static void Conferir(SituacaoDaPresenca situacao, Guid? motivoId)
    {
        if ((situacao, motivoId) is not ((SituacaoDaPresenca.Presente, null) or (SituacaoDaPresenca.Falta, not null)))
        {
            throw new InvalidOperationException("Conteúdo da presença inválido.");
        }
    }

    private sealed record Gravado(SituacaoDaPresenca Situacao, Guid? MotivoId);
}
