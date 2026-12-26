namespace Unifesspa.UniPlus.Selecao.Infrastructure.Seguranca;

using System.Globalization;
using System.Text;

using Application.Abstractions;

using Persistence.Cryptography;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

/// <summary>O resumo cobre o pedido e o código: o mesmo código noutro pedido tem outro resumo.</summary>
internal sealed class ResumoDoCodigoDoEmail(IUniPlusBlindIndexService blindIndex) : IResumoDoCodigoDoEmail
{
    public Task<byte[]> ResumirAsync(Guid confirmacaoId, string codigo, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        string texto = string.Create(CultureInfo.InvariantCulture, $"{confirmacaoId:D}:{codigo}");

        return blindIndex.ComputarAsync(SelecaoEncryptionKeys.ConfirmacaoHmac, Encoding.UTF8.GetBytes(texto), cancellationToken);
    }
}
