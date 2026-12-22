namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

/// <summary>Consulta e registra as confirmações de interesse, no máximo uma por inscrição e chamada.</summary>
public interface IManifestacoesDeInteresseRepository
{
    /// <summary>A confirmação da inscrição na chamada, ou nulo quando ela ainda não confirmou.</summary>
    Task<ManifestacaoDeInteresseRecebida?> ObterAsync(Guid inscricaoId, NumeroDaChamada numeroDaChamada, CancellationToken cancellationToken = default);

    /// <summary>Adiciona a confirmação à transação atual.</summary>
    void Adicionar(ManifestacaoDeInteresseRecebida manifestacao);
}
