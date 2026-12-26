namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A ordem e o filtro da lista das pessoas de um curso.</summary>
public static class ListaDasPessoasDoCurso
{
    /// <summary>
    /// Pela posição no curso e, depois, os eliminados pelo número da inscrição. A lista de espera de uma modalidade segue a colocação
    /// nela, que não é a posição: quem escolheu o curso como 1ª opção vem antes de quem o escolheu como 2ª.
    /// </summary>
    internal static IReadOnlyList<PessoaDoCurso> EmOrdem(IEnumerable<PessoaDoCurso> pessoas, FiltroDasPessoasDoCalculo filtro)
    {
        string? listaDeEspera = filtro.Situacao == SituacaoNoCurso.ListaDeEspera ? filtro.Modalidade : null;
        return [.. pessoas
            .OrderBy(pessoa => ColocacaoEm(pessoa, listaDeEspera) ?? int.MaxValue)
            .ThenBy(static pessoa => pessoa.Posicao ?? int.MaxValue)
            .ThenBy(static pessoa => pessoa.NumeroInscricao, StringComparer.Ordinal)
            .ThenBy(static pessoa => pessoa.InscricaoId)];
    }

    internal static bool Aparece(PessoaDoCurso pessoa, FiltroDasPessoasDoCalculo filtro, bool calculoConcluido) =>
        (filtro.Situacao is not { } situacao || SituacaoDe(pessoa, calculoConcluido) == situacao)
        && (filtro.Modalidade is not { } modalidade || pessoa.Modalidades.Contains(modalidade, StringComparer.Ordinal))
        && (!filtro.Remanejadas || pessoa.Vaga is { } vaga && Remanejada(vaga));

    internal static bool Remanejada(VagaDaPessoaNoCurso vaga) => !string.Equals(vaga.ModalidadeDaVaga, vaga.ModalidadeUtilizada, StringComparison.Ordinal);

    public static SituacaoNoCurso SituacaoDe(PessoaDoCurso pessoa, bool calculoConcluido)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return new ConclusaoNoCurso
        {
            Eliminada = pessoa.Eliminada,
            TemVagaNoCurso = pessoa.Vaga is not null,
            EmDisputaPelaUltimaVaga = pessoa.EmDisputaPelaUltimaVaga,
            EsperaVaga = pessoa.Colocacoes.Count > 0,
            TemVagaEmOutroCurso = pessoa.TemVagaEmOutroCurso,
            CalculoConcluido = calculoConcluido,
        }.Situacao;
    }

    public static PessoaDoCurso PessoaDe(ParticipacaoNoCalculo participacao, bool temVaga)
    {
        ArgumentNullException.ThrowIfNull(participacao);
        return new()
        {
            InscricaoId = participacao.InscricaoId,
            NumeroInscricao = null,
            NumeroDaOpcao = participacao.NumeroDaOpcao,
            Posicao = participacao.Posicao,
            Modalidades = participacao.Modalidades,
            Eliminada = participacao.Situacao == SituacaoDaParticipacao.Eliminada,
            EmDisputaPelaUltimaVaga = participacao.EmDisputaPelaUltimaVaga,
            Vaga = participacao.Vaga is { } vaga ? new(vaga.ModalidadeDaVaga, vaga.ModalidadeUtilizada) : null,
            TemVagaEmOutroCurso = temVaga && participacao.Vaga is null,
            Colocacoes = [.. participacao.Colocacoes.Select(static item => new ColocacaoDaPessoaNaModalidade(item.Modalidade, item.Colocacao))],
        };
    }

    private static int? ColocacaoEm(PessoaDoCurso pessoa, string? modalidade) => modalidade is null
        ? null
        : pessoa.Colocacoes.FirstOrDefault(colocacao => string.Equals(colocacao.Modalidade, modalidade, StringComparison.Ordinal))?.Colocacao;
}
