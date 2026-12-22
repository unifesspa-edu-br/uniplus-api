namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

/// <summary>
/// A proteção das respostas de cifra individual do comprovante: cifra ao gravar e, ao ler, decifra, confere que o envelope é
/// deste comprovante (HMAC de id e valores) e que os dados restaurados são os que o hash dele cobre.
/// </summary>
internal sealed class SensiveisDoComprovante
{
    private static readonly JsonSerializerOptions OpcoesJson = OpcoesJsonDeDocumento.Criar(new());

    /// <summary>Entra no HMAC dos comprovantes já gravados.</summary>
    private const string TipoDoRegistro = "comprovante";

    private readonly CifraPresaAoRegistro _cifra;

    public SensiveisDoComprovante(IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex) =>
        _cifra = new CifraPresaAoRegistro(encryption, blindIndex, TipoDoRegistro);

    /// <summary>Cifra as respostas sensíveis do comprovante emitido e guarda o envelope com o HMAC que o prende a ele.</summary>
    public async Task GuardarAsync(ComprovanteInscricao comprovante, CancellationToken cancellationToken)
    {
        if (comprovante.RespostasSensiveis.Count == 0)
        {
            return;
        }

        byte[] plano = JsonSerializer.SerializeToUtf8Bytes(comprovante.RespostasSensiveis, OpcoesJson);
        ConteudoCifradoDoRegistro gravado = await _cifra.CifrarAsync(comprovante.Id, plano, cancellationToken).ConfigureAwait(false);
        comprovante.GuardarSensiveisCifrados(gravado.Cifrado, gravado.Hmac);
    }

    /// <summary>Devolve ao comprovante lido as respostas sensíveis decifradas; falha alto se o envelope não for dele.</summary>
    public async Task RestaurarAsync(ComprovanteInscricao comprovante, CancellationToken cancellationToken)
    {
        if (comprovante.SensiveisCifrados is null && comprovante.SensiveisHmac is null)
        {
            return;
        }

        if (comprovante.SensiveisCifrados is not { } cifrados || comprovante.SensiveisHmac is not { } hmac)
        {
            throw new InvalidOperationException($"O comprovante {comprovante.Id} tem só uma das colunas dos dados sensíveis: o envelope cifrado e o HMAC andam juntos.");
        }

        byte[] plano = await _cifra
            .DecifrarAsync(comprovante.Id, new ConteudoCifradoDoRegistro(cifrados, hmac), cancellationToken).ConfigureAwait(false);
        comprovante.RestaurarSensiveis(Ler(comprovante.Id, plano));
        ConferirIntegridade(comprovante);
    }

    private static void ConferirIntegridade(ComprovanteInscricao comprovante)
    {
        if (!comprovante.IntegridadeConfere())
        {
            throw new InvalidOperationException($"Os dados sensíveis restaurados do comprovante {comprovante.Id} não são os que o hash dele cobre.");
        }
    }

    private static Dictionary<string, JsonElement> Ler(Guid comprovanteId, byte[] plano) =>
        ObjetoDeValorGravado.DesserializarDocumento(
            () => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(plano, OpcoesJson),
            nameof(ComprovanteInscricao.RespostasSensiveis))
        ?? throw new InvalidOperationException($"As respostas sensíveis do comprovante {comprovanteId} decifradas não são um objeto JSON.");
}
