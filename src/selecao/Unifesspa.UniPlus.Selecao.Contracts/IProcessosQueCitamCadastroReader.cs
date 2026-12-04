namespace Unifesspa.UniPlus.Selecao.Contracts;

public interface IProcessosQueCitamCadastroReader
{
    Task<ProcessosQueCitamCadastro> ListarAsync(CadastroCitadoPorProcesso cadastro, Guid origemId, int quantidadeListada, CancellationToken cancellationToken = default);
}
