namespace Unifesspa.UniPlus.Ingresso.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Para que a pessoa foi convocada. O código de cada membro é o valor gravado na coluna <c>tipo</c>.</summary>
[DescricaoDoContrato("Para que uma pessoa foi convocada: para ocupar uma vaga ou para o cadastro de reserva.")]
public enum TipoDaConvocacao
{
    [CodigoDeContrato("VAGA", "Vaga", Descricao = "A pessoa foi convocada para ocupar uma vaga.")]
    Vaga = 1,
    [CodigoDeContrato("CADASTRO_DE_RESERVA", "Cadastro de reserva", Descricao = "A pessoa foi convocada para o cadastro de reserva.")]
    CadastroDeReserva = 2,
}
