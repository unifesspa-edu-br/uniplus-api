namespace unifesspa.uniplus.autorizacao.registrodeacesso;

using global::Avro;
using global::Avro.Specific;

using Unifesspa.UniPlus.Infrastructure.Core.Authorization.Avro;

/// <summary>
/// O que a consulta de conta pelo CPF acrescenta ao registro de acesso, na forma Avro: o momento da entrada, a situação
/// da busca e a banca solicitada, todos como texto. Nunca leva o CPF, o nome nem o identificador da conta procurada. A
/// ordem dos campos é a do esquema.
/// </summary>
public sealed class ConsultaDeContaDoRegistro : ISpecificRecord
{
    /// <summary>Momento da entrada, em valor oficial: INICIO ou FINAL.</summary>
    public string Momento { get; set; } = string.Empty;

    /// <summary>Situação da busca, em valor oficial; ausente na entrada de início.</summary>
    public string? Situacao { get; set; }

    /// <summary>Banca informada no endereço, quando o lugar dela não se resolve.</summary>
    public string? BancaSolicitadaId { get; set; }

    /// <inheritdoc />
    public Schema Schema => EsquemaDoRegistroDeAcesso.ConsultaDeConta;

    /// <inheritdoc />
    public object Get(int fieldPos) => fieldPos switch
    {
        0 => Momento,
        1 => Situacao!,
        2 => BancaSolicitadaId!,
        _ => throw new AvroRuntimeException($"Posição de campo inválida em ConsultaDeContaDoRegistro.Get: {fieldPos}"),
    };

    /// <inheritdoc />
    public void Put(int fieldPos, object fieldValue)
    {
        switch (fieldPos)
        {
            case 0:
                Momento = (string)fieldValue;
                break;
            case 1:
                Situacao = (string?)fieldValue;
                break;
            case 2:
                BancaSolicitadaId = (string?)fieldValue;
                break;
            default:
                throw new AvroRuntimeException($"Posição de campo inválida em ConsultaDeContaDoRegistro.Put: {fieldPos}");
        }
    }
}
