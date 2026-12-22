namespace Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;

using System.Globalization;

using Kernel.Results;

public sealed record ProtocoloConvocacao
{
    // Os últimos hexadecimais do identificador são os aleatórios; os primeiros são o instante de criação.
    private const int DigitosDaChamada = 12;

    public string Valor { get; }

    private ProtocoloConvocacao(string valor) => Valor = valor;

    /// <summary>
    /// Data da publicação, número da chamada, trecho do identificador da chamada e ordem em que a pessoa entrou.
    /// O trecho distingue chamadas de mesmo número publicadas no mesmo dia em processos diferentes.
    /// </summary>
    public static ProtocoloConvocacao Gerar(Guid chamadaId, int numeroDaChamada, int sequencial, DateTimeOffset dataPublicacao)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(chamadaId, Guid.Empty);
        string trechoDaChamada = chamadaId.ToString("N")[^DigitosDaChamada..];
        return new ProtocoloConvocacao(string.Create(
            CultureInfo.InvariantCulture,
            $"CONV-{dataPublicacao.UtcDateTime:yyyyMMdd}-{numeroDaChamada:D2}-{trechoDaChamada}-{sequencial:D5}"));
    }

    public override string ToString() => Valor;
}
