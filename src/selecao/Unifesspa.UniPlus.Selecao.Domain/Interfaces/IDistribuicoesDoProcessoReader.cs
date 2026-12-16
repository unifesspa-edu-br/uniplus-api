namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed record ContagemDaModalidade(string Codigo, string Nome, long Inscricoes);

public sealed record ContagemDaOpcaoDaOferta(
    Guid OfertaCursoId, int Ordem, long Inscricoes, long SemModalidadeApurada, IReadOnlyList<ContagemDaModalidade> Modalidades);

public sealed record ContagensDasDistribuicoes(long TotalDeInscricoesEnviadas, IReadOnlyList<ContagemDaOpcaoDaOferta> Opcoes);

public interface IDistribuicoesDoProcessoReader
{
    Task<ContagensDasDistribuicoes> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);
}
