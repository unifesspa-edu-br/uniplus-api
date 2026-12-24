namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>Um cálculo da classificação registrado, só com os totais: nenhuma inscrição é identificada.</summary>
/// <param name="Id">O identificador do cálculo.</param>
/// <param name="CicloDoItem">O ciclo do item do edital: a numeração dos cálculos recomeça quando ele muda.</param>
/// <param name="NumeroDoCalculo">O número do cálculo no item e no ciclo, a partir de 1; o maior é o mais recente.</param>
/// <param name="Situacao">Concluído ou interrompido por empate na última vaga de algum curso.</param>
/// <param name="CalculadoEm">Quando o cálculo foi registrado, e não quando foi pedido de novo.</param>
/// <param name="Totais">As quantidades do resultado.</param>
public sealed record CalculoDaClassificacaoDto(Guid Id, int CicloDoItem, int NumeroDoCalculo, CodigoComRotulo<SituacaoDoCalculo> Situacao,
    DateTimeOffset CalculadoEm, TotaisDoCalculoDto Totais);

/// <summary>As quantidades de um cálculo. Quem escolheu dois cursos conta uma vez.</summary>
/// <param name="Inscricoes">Inscrições que participaram do cálculo.</param>
/// <param name="ComVaga">Inscrições com vaga.</param>
/// <param name="EmListaDeEspera">Inscrições em alguma lista de espera; nulo no cálculo interrompido, que não tem lista de espera.</param>
/// <param name="Eliminadas">Inscrições eliminadas em todos os cursos que escolheram.</param>
/// <param name="VagasSemCandidato">Vagas que sobraram porque não há quem as ocupe.</param>
/// <param name="VagasSemDecisao">Vagas em disputa por empate, ou que dependem dessa disputa.</param>
/// <param name="CursosInterrompidosPorEmpate">Cursos em que pessoas empatadas disputam a última vaga.</param>
public sealed record TotaisDoCalculoDto(int Inscricoes, int ComVaga, int? EmListaDeEspera, int Eliminadas,
    int VagasSemCandidato, int VagasSemDecisao, int CursosInterrompidosPorEmpate)
{
    internal static TotaisDoCalculoDto De(ClassificacaoCalculada resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        IGrouping<Guid, ParticipacaoNaClassificacao>[] pessoas =
            [.. resultado.Ofertas.SelectMany(static oferta => oferta.Participacoes).GroupBy(static participacao => participacao.InscricaoId)];
        VagasDaModalidadeNoCalculo[] vagas = [.. resultado.Ofertas.SelectMany(static oferta => oferta.Vagas)];
        return new(
            pessoas.Length,
            resultado.Ofertas.Sum(static oferta => oferta.Preenchidas.Count),
            resultado is ClassificacaoConcluida concluida ? NaListaDeEspera(concluida) : null,
            pessoas.Count(static pessoa => ClassificacaoCalculada.EliminadaEmTodosOsCursos(pessoa.Select(static participacao => participacao.Situacao))),
            vagas.Sum(static item => item.SemCandidato),
            vagas.Sum(static item => item.EmDisputa + item.NaoCalculadas),
            resultado.Ofertas.Count(static oferta => oferta.Situacao == SituacaoDaOfertaNoCalculo.InterrompidaPorEmpate));
    }

    private static int NaListaDeEspera(ClassificacaoConcluida resultado) => resultado.ListasDeEspera
        .SelectMany(static lista => lista.Modalidades).SelectMany(static modalidade => modalidade.Colocacoes)
        .Select(static colocacao => colocacao.InscricaoId).Distinct().Count();
}
