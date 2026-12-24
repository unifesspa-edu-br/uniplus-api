namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Monta a resposta de cada pessoa de um curso, só com o que as decisões permitem.</summary>
/// <param name="nomes">Vazio para quem não pode ver nomes.</param>
internal sealed class MontagemDasPessoasDoCalculo(CursoNoCalculoLido curso, DecisoesDaProjecao decisoes, IReadOnlyDictionary<Guid, string?> nomes)
{
    private readonly ModalidadeDaPessoaNoCalculoDto[] _modalidades = NaOrdemDoEdital(curso);

    internal PessoaDoCalculoDto Montar(PessoaDoCurso pessoa, ParticipacaoNoCalculo participacao)
    {
        PessoaDoCalculoDto semDadoSensivel = SemDadoSensivel(pessoa, participacao);
        return decisoes.PermitePropriedade<PessoaNoCalculoDto>(nameof(PessoaNoCalculoDto.Modalidades))
            ? semDadoSensivel with
            {
                Situacao = CodigoComRotulo<SituacaoNoCurso>.De(ListaDasPessoasDoCurso.SituacaoDe(pessoa, curso.CalculoConcluido)),
                Modalidades = [.. _modalidades.Where(modalidade => pessoa.Modalidades.Contains(modalidade.Codigo, StringComparer.Ordinal))],
                Vaga = pessoa.Vaga is { } vaga
                    ? new(Modalidade(vaga.ModalidadeDaVaga), Modalidade(vaga.ModalidadeUtilizada), ListaDasPessoasDoCurso.Remanejada(vaga)) : null,
                ColocacoesNaListaDeEspera = [.. _modalidades.Join(pessoa.Colocacoes, static modalidade => modalidade.Codigo,
                    static item => item.Modalidade, static (modalidade, item) => new ColocacaoNaListaDeEsperaDto(modalidade, item.Colocacao))],
                Desempate = participacao.Desempate is { } criterio ? Desempate(criterio) : null,
            }
            : semDadoSensivel;
    }

    /// <summary>O mesmo que <see cref="Montar"/>, com as edições do ENEM, que não dizem a modalidade de ninguém.</summary>
    internal DetalheDaPessoaDoCalculoDto Detalhar(PessoaDoCurso pessoa, ParticipacaoNoCalculo participacao) =>
        DetalheDaPessoaDoCalculoDto.De(Montar(pessoa, participacao), EdicoesDaPessoaNoCalculo.De(participacao, curso.Configuracao.Avaliacao));

    private PessoaDoCalculoDto SemDadoSensivel(PessoaDoCurso pessoa, ParticipacaoNoCalculo participacao) => new()
    {
        InscricaoId = pessoa.InscricaoId,
        NumeroInscricao = pessoa.NumeroInscricao,
        Nome = nomes.GetValueOrDefault(pessoa.InscricaoId),
        Opcao = pessoa.NumeroDaOpcao,
        Eliminada = pessoa.Eliminada,
        Posicao = pessoa.Posicao,
        NotaFinal = participacao.NotaFinal,
        NotaSemAcrescimo = participacao.NotaSemAcrescimo,
        AcrescimoAplicado = participacao.AcrescimoAplicado,
        EmpateSemCriterio = participacao.EmpateSemCriterio,
        CausasDaEliminacao = pessoa.Eliminada ? CausasDaEliminacaoNoCalculo.De(participacao, curso.Configuracao.Avaliacao) : [],
    };

    private DesempateDaPessoaDto Desempate(CriterioQueDesempatou criterio) => new(criterio.Codigo,
        CatalogoDe<RegraDeDesempate>.Obter(criterio.Codigo).Rotulo(), criterio.AreaDoEnem is { } area ? AreasDoEnemNoCalculo.Da(area, curso.Configuracao.Avaliacao) : null);

    private ModalidadeDaPessoaNoCalculoDto Modalidade(string codigo) =>
        _modalidades.Single(modalidade => string.Equals(modalidade.Codigo, codigo, StringComparison.Ordinal));

    private static ModalidadeDaPessoaNoCalculoDto[] NaOrdemDoEdital(CursoNoCalculoLido curso)
    {
        VagasDeclaradas vagas = curso.Configuracao.Vagas;
        ConfiguracaoDistribuicaoVagas oferta = vagas.DistribuicaoVagas.Single(item => item.OfertaCursoOrigemId == curso.OfertaCursoOrigemId);
        return [.. vagas.Preenchimento!.OrdemDeOcupacao.Join(oferta.Modalidades, static posicao => posicao.ModalidadeCodigo,
            static modalidade => modalidade.Codigo, static (_, modalidade) => new ModalidadeDaPessoaNoCalculoDto(modalidade.Codigo, modalidade.Nome), StringComparer.Ordinal)];
    }
}
