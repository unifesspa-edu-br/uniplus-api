namespace Unifesspa.UniPlus.Configuracao.Application.Persistence;

using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// Porta do cadastro de pessoas que assinam documentos. A localização pelo CPF usa o índice cego, calculado pela
/// infraestrutura; quem chama entrega o CPF e nunca vê a cifra.
/// </summary>
public interface IRepositorioDosAssinantes
{
    /// <summary>A pessoa rastreada, só se pertence à unidade informada; de outra unidade ou removida, nulo.</summary>
    Task<PessoaCadastradaParaAssinar?> ObterPorIdNaUnidadeAsync(Guid id, Guid unidadeId, CancellationToken cancellationToken);

    /// <summary>A pessoa rastreada que casa, na mesma busca, a referência do convite e o CPF; senão, nulo.</summary>
    Task<PessoaCadastradaParaAssinar?> ObterPorReferenciaDoConviteECpfAsync(Guid referenciaDoConvite, Cpf cpf, CancellationToken cancellationToken);

    /// <summary>Existe cadastro com o CPF, ativo ou inativo, não removido.</summary>
    Task<bool> ExisteCpfAsync(Cpf cpf, CancellationToken cancellationToken);

    Task AdicionarAsync(PessoaCadastradaParaAssinar pessoa, CancellationToken cancellationToken);

    /// <summary>Grava no cadastro rastreado o estado atual de uma pessoa obtida por esta porta, antes de salvar.</summary>
    Task AtualizarAsync(PessoaCadastradaParaAssinar pessoa, CancellationToken cancellationToken);

    /// <summary>Marca a pessoa para remoção lógica, depois de <see cref="PessoaCadastradaParaAssinar.Remover"/> aceitar.</summary>
    void Remover(PessoaCadastradaParaAssinar pessoa);

    /// <summary>As pessoas não removidas da unidade, para leitura.</summary>
    Task<IReadOnlyList<PessoaCadastradaParaAssinar>> ListarDaUnidadeAsync(Guid unidadeId, CancellationToken cancellationToken);
}
