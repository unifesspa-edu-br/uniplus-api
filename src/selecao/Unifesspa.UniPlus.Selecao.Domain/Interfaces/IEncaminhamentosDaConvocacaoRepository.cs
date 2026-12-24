namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As convocações que foram às bancas e a avaliação de cada uma.</summary>
public interface IEncaminhamentosDaConvocacaoRepository
{
    /// <summary>Inclui o encaminhamento e a avaliação dele na transação atual, sem confirmá-la.</summary>
    void Adicionar(EncaminhamentoDaConvocacao encaminhamento, AvaliacaoDaConvocacao avaliacao);

    /// <summary>As análises a que a convocação já foi, cada uma pela primeira banca que o edital declara para ela.</summary>
    Task<IReadOnlySet<Guid>> ListarAnalisesJaEncaminhadasAsync(Guid convocacaoId, CancellationToken cancellationToken);

    /// <summary>
    /// As análises a que cada convocação informada já foi, numa leitura só: pela convocação, a primeira banca de cada uma.
    /// </summary>
    Task<ILookup<Guid, Guid>> ListarAnalisesJaEncaminhadasDasConvocacoesAsync(
        IReadOnlyCollection<Guid> convocacaoIds, CancellationToken cancellationToken);

    /// <summary>
    /// Quantas pessoas da chamada cada banca informada já recebeu, encaminhadas pelo sistema ou indicadas pela unidade; a que não
    /// recebeu nenhuma não consta. Só vale até o fim da transação para quem já travou essas bancas.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, int>> ContarPessoasPorBancaAsync(
        Guid chamadaId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken);

    /// <summary>
    /// As convocações com formulário enviado, em ordem de identificador e a partir da seguinte à informada, encaminhadas ou não.
    /// </summary>
    Task<IReadOnlyList<EnvioAConferir>> ListarEnviosAConferirAsync(
        Guid? depoisDaConvocacaoId, int limite, CancellationToken cancellationToken);

    /// <summary>
    /// Tenta ficar com a conferência dos encaminhamentos pendentes até o fim da transação atual; falso quando outra réplica a faz.
    /// </summary>
    Task<bool> TentarExclusividadeDaConferenciaAsync(CancellationToken cancellationToken);
}
