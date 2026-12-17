namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Efeito do recebimento do retorno de uma parte.</summary>
public enum EfeitoDoRecebimentoDoRetorno
{
    SemEfeito,
    RegistrarSoORecebimento,
    RegistrarLoteERecebimento,
    RecusarEnvioSuperado
}
