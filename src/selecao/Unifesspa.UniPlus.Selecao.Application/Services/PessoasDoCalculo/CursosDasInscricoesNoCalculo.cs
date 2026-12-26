namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Como cada inscrição lida de um cálculo ficou em cada curso que escolheu, só com o que as decisões permitem.</summary>
internal static class CursosDasInscricoesNoCalculo
{
    // O nome é da inscrição, não de cada curso: quem o mostra o põe fora do curso.
    private static readonly Dictionary<Guid, string?> SemNomes = [];

    /// <param name="lido">O cálculo, só com as inscrições pedidas.</param>
    /// <param name="edital">O que o cálculo leu, e não o atual: a ordem das modalidades e os nomes dos cursos são os dele.</param>
    /// <param name="decisoes">O que quem consulta pode ver.</param>
    /// <param name="edicoes">As edições do ENEM de um curso, ou nulo quando a resposta não as leva.</param>
    /// <returns>Os cursos de cada inscrição, na ordem das opções.</returns>
    internal static ILookup<Guid, CursoDaInscricaoAvaliadaDto> De(CalculoDaClassificacao lido, ConfiguracaoPublicada edital,
        DecisoesDaProjecao decisoes, Func<ParticipacaoNoCalculo, AvaliacaoDeclarada, IReadOnlyList<EdicaoDaPessoaNoCalculoDto>?> edicoes)
    {
        IReadOnlyDictionary<Guid, string> nomes = NomesDosCursosDoProcesso.De(edital.Vagas);
        HashSet<Guid> comVaga = [.. lido.Inscricoes.Where(static inscricao => inscricao.TemVaga).Select(static inscricao => inscricao.InscricaoId)];
        return lido.Ofertas.Where(static oferta => oferta.Participacoes.Count > 0)
            .SelectMany(oferta =>
            {
                MontagemDasPessoasDoCalculo montagem = new(new(lido, oferta.OfertaCursoOrigemId, edital, []), decisoes, SemNomes);
                return oferta.Participacoes.Select(participacao => (participacao.InscricaoId, Curso: CursoDaInscricaoAvaliadaDto.De(
                    oferta.OfertaCursoOrigemId, nomes[oferta.OfertaCursoOrigemId],
                    montagem.Montar(Pessoa(participacao, comVaga.Contains(participacao.InscricaoId)), participacao),
                    edicoes(participacao, edital.Avaliacao))));
            })
            .OrderBy(static item => item.Curso.Opcao).ToLookup(static item => item.InscricaoId, static item => item.Curso);
    }

    private static PessoaDoCurso Pessoa(ParticipacaoNoCalculo participacao, bool temVaga) => new()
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
