namespace Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

public interface IConferenciaDoTextoFormatado
{
    IReadOnlyList<RecusaDoTextoFormatado> Conferir(string textoNormalizado);
}
