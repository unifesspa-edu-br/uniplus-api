namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que se precisa saber de uma banca da fase ou da etapa para dizer que análise ela faz.</summary>
/// <param name="Id">A banca que o edital declara.</param>
/// <param name="Tipo">O tipo que a banca copiou do cadastro.</param>
/// <param name="Categorias">Os códigos das categorias de documento, sem repetição e em ordem; vazio quando a banca atende todos os candidatos.</param>
/// <param name="Modalidades">As modalidades da convocação que a banca atende.</param>
/// <param name="Composicao">A composição que o edital exige da banca; nula quando ele não a declara.</param>
internal sealed record BancaDaAnalise(
    Guid Id, TipoDeBancaCopiado Tipo, IReadOnlyList<string> Categorias, FiltroDeModalidades Modalidades, ComposicaoDeclarada? Composicao)
{
    /// <summary>
    /// Se as duas bancas, do mesmo tipo e das mesmas categorias, fazem a mesma análise. Sem modalidades declaradas não se sabe quem
    /// a banca atende, e ela não se junta a nenhuma outra.
    /// </summary>
    internal bool FazAMesmaAnaliseQue(BancaDaAnalise outra) =>
        Id == outra.Id
        || (Tipo.RecebeConvocados == outra.Tipo.RecebeConvocados && Modalidades.MesmaCompetencia(outra.Modalidades));
}
