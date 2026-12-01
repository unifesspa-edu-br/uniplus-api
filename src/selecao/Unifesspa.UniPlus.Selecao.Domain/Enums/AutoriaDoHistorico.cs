namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum AutoriaDoHistorico
{
    [CodigoDeContrato("PESSOA_CANDIDATA", "PessoaCandidata", Descricao = "PessoaCandidata")]
    PessoaCandidata = 1,
    [CodigoDeContrato("SERVIDOR", "Servidor", Descricao = "Servidor")]
    Servidor,
    [CodigoDeContrato("SISTEMA", "Sistema", Descricao = "Sistema")]
    Sistema,
}
