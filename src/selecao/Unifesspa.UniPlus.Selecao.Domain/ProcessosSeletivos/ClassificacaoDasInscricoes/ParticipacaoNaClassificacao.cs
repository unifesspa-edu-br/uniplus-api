namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

/// <summary>O resultado de uma pessoa candidata numa oferta de curso que escolheu.</summary>
/// <param name="NumeroDaOpcao">1 para a 1ª opção de curso, 2 para a 2ª.</param>
/// <param name="Modalidades">Os códigos das modalidades em que a pessoa concorre na oferta, em ordem alfabética.</param>
/// <param name="Edicoes">Todas as edições do ENEM comparadas, com as causas de eliminação de cada uma.</param>
/// <param name="Nota">Nula só quando a pessoa foi eliminada.</param>
/// <param name="Posicao">
/// A posição entre todas as pessoas do curso, com a 1ª e a 2ª opção juntas; por si só, não indica vaga. Nula só quando a pessoa foi eliminada.
/// </param>
/// <param name="EmDisputaPelaUltimaVaga">Se a pessoa está entre as que empataram, sem critério que as separe, na última vaga.</param>
public sealed record ParticipacaoNaClassificacao(
    Guid InscricaoId,
    int NumeroDaOpcao,
    IReadOnlyList<string> Modalidades,
    ResultadoDaEscolhaDaEdicao Edicoes,
    NotaFinalDaOferta? Nota,
    PosicaoNaOrdem? Posicao,
    bool EmDisputaPelaUltimaVaga)
{
    public SituacaoDaParticipacao Situacao => Nota is null ? SituacaoDaParticipacao.Eliminada : SituacaoDaParticipacao.Classificavel;

    /// <summary>Só a identidade da inscrição: a nota, as modalidades e a disputa, que revela a cota, não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => $"Inscrição {InscricaoId}";
}
