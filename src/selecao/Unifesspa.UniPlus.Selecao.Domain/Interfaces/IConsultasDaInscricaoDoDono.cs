namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public interface IConsultasDaInscricaoDoDono
{
    Task<IReadOnlyList<string>> ObterContasPorProcessoECpfAsync(Guid processoSeletivoId, Cpf cpf, CancellationToken cancellationToken = default);

    Task<DonoDaInscricao?> ObterDonoDaAtivaPorProcessoECpfAsync(Guid processoSeletivoId, Cpf cpf, CancellationToken cancellationToken = default);

    Task<DonoDaInscricao?> ObterDonoDaUltimaPorProcessoECpfAsync(Guid processoSeletivoId, Cpf cpf, CancellationToken cancellationToken = default);

    Task<string?> ObterContaPorIdECpfAsync(Guid id, Cpf cpf, CancellationToken cancellationToken = default);

    Task<Inscricao?> ObterPorIdECpfEContaAsync(Guid id, Cpf cpf, string contaId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InscricaoNaListaDoDono>> ObterTodasPorCpfEContaAsync(Cpf cpf, string contaId, CancellationToken cancellationToken = default);

    Task<bool> ExisteArquivoDoDonoAsync(Guid arquivoId, Guid processoSeletivoId, Cpf cpf, string contaId, CancellationToken cancellationToken = default);
}
