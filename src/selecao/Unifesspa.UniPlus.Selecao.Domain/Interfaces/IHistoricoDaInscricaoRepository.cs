namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public interface IHistoricoDaInscricaoRepository
{
    void Adicionar(HistoricoDaResposta historico);
    void Adicionar(HistoricoDoDocumento historico);
}
