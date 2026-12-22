namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

/// <summary>
/// Consulta e registra os prazos da manifestação de interesse. O prazo vigente de uma chamada é o que nenhum outro substituiu.
/// </summary>
public interface IPrazosDaManifestacaoDeInteresseRepository
{
    /// <summary>O prazo vigente da chamada, ou nulo quando ela ainda não tem prazo.</summary>
    Task<PrazoDaManifestacaoDeInteresse?> ObterVigenteAsync(Guid processoSeletivoId, NumeroDaChamada numeroDaChamada, CancellationToken cancellationToken = default);

    /// <summary>Os prazos vigentes do processo, um por chamada, em ordem crescente do número da chamada.</summary>
    Task<IReadOnlyList<PrazoDaManifestacaoDeInteresse>> ListarVigentesAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>Adiciona o prazo à transação atual.</summary>
    void Adicionar(PrazoDaManifestacaoDeInteresse prazo);
}
