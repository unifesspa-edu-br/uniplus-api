namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Por que uma pessoa da lista de assinantes da fase ficou de fora do documento emitido.</summary>
public enum CausaDoAssinantePulado
{
    [CodigoDeContrato("REPETIDO", "A pessoa já está em posição anterior da lista")]
    Repetido = 1,

    [CodigoDeContrato("NAO_CADASTRADO", "A pessoa não consta do cadastro de assinantes")]
    NaoCadastrado = 2,

    [CodigoDeContrato("INATIVO", "A pessoa está inativa no cadastro de assinantes")]
    Inativo = 3,

    [CodigoDeContrato("SEM_ACEITE_VIGENTE", "A pessoa não tem o aceite do papel de assinante em vigor")]
    SemAceiteVigente = 4,

    [CodigoDeContrato("SEM_AUTORIDADE", "A pessoa não tem autoridade para assinar pela unidade responsável pela fase")]
    SemAutoridade = 5,
}
