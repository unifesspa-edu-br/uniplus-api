namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum AutoriaDoHistorico
{
    [CodigoDeContrato("PESSOA_CANDIDATA", "Pessoa candidata")]
    PessoaCandidata = 1,
    [CodigoDeContrato("SERVIDOR", "Servidor")]
    Servidor,
    [CodigoDeContrato("SISTEMA", "Sistema")]
    Sistema,
}
