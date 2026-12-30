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
        PresencaNaSessao.ConferirSituacao(situacao, motivoId);
        byte[] conteudo = JsonSerializer.SerializeToUtf8Bytes(new Gravado(situacao, motivoId));
        return await _cifra.CifrarAsync(id, conteudo, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<(SituacaoDaPresenca Situacao, Guid? MotivoId)> RestaurarAsync(
        Guid id, ConteudoCifradoDoRegistro cifrado, CancellationToken cancellationToken)
    {
        Gravado gravado = await DecifrarAsync(id, cifrado, cancellationToken).ConfigureAwait(false);
        PresencaNaSessao.ConferirSituacao(gravado.Situacao, gravado.MotivoId);
        return (gravado.Situacao, gravado.MotivoId);
    }

    internal async Task GuardarAsync(PresencaNaSessao presenca, CancellationToken cancellationToken)
    {
        ConteudoCifradoDoRegistro cifrado = await GuardarAsync(presenca.Id, presenca.Situacao, presenca.MotivoId, cancellationToken).ConfigureAwait(false);
        presenca.GuardarSituacaoCifrada(cifrado.Cifrado, cifrado.Hmac);
    }

    internal async Task RestaurarAsync(PresencaNaSessao presenca, CancellationToken cancellationToken)
    {
        Gravado gravado = await DecifrarAsync(presenca.Id,
            new ConteudoCifradoDoRegistro(presenca.SituacaoCifrada, presenca.SituacaoHmac), cancellationToken).ConfigureAwait(false);
        presenca.RestaurarSituacao(gravado.Situacao, gravado.MotivoId);
    }

    private async Task<Gravado> DecifrarAsync(Guid id, ConteudoCifradoDoRegistro cifrado, CancellationToken cancellationToken)
    {
        byte[] conteudo = await _cifra.DecifrarAsync(id, cifrado, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<Gravado>(conteudo) ?? throw new InvalidOperationException("Conteúdo da presença inválido.");
    }

    private sealed record Gravado(SituacaoDaPresenca Situacao, Guid? MotivoId);
}
