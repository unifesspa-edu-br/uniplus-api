namespace Unifesspa.UniPlus.Selecao.Infrastructure.Classificacao;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal sealed class ResultadoDaPessoaNaClassificacaoPublicado(UniPlusDbContext context, ILeitorDoCalculoDasInscricoes leitor)
    : IResultadoDaPessoaNaClassificacao
{
    public async Task<ResultadoDaPessoaNaClassificacao?> ObterAsync(
        Guid processoSeletivoId, Guid ultimoAtoDaCadeiaId, Guid inscricaoId, CancellationToken cancellationToken)
    {
        Guid? calculoId = await context.PublicacoesDoCalculo.AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == processoSeletivoId && p.AtoDoProcessoId == ultimoAtoDaCadeiaId)
            .Select(static p => (Guid?)p.CalculoId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (calculoId is null) return null;
        CalculoDaClassificacao calculo = await leitor.LerAsync(processoSeletivoId, calculoId.Value, [inscricaoId], cancellationToken)
            .ConfigureAwait(false) ?? throw new InvalidOperationException("O cálculo ligado ao ato não foi encontrado.");
        InscricaoNoCalculo? inscricao = calculo.Inscricoes.SingleOrDefault(i => i.InscricaoId == inscricaoId);
        if (inscricao is null) return Montar(calculo, null, null);
        ParecerDaPessoaNaClassificacao? parecer = await ParecerAsync(processoSeletivoId, calculo.Id, inscricaoId, cancellationToken).ConfigureAwait(false);
        return Montar(calculo, inscricao, parecer);
    }

    internal static ResultadoDaPessoaNaClassificacao Montar(
        CalculoDaClassificacao calculo, InscricaoNoCalculo? inscricao, ParecerDaPessoaNaClassificacao? parecer) => inscricao is null
        ? new(calculo.VersaoConfiguracaoId, [], null, null)
        : new(calculo.VersaoConfiguracaoId, Cursos(calculo, inscricao), parecer, inscricao.Sentido);

    private static List<ResultadoDaPessoaNoCurso> Cursos(CalculoDaClassificacao calculo, InscricaoNoCalculo inscricao)
    {
        List<ResultadoDaPessoaNoCurso> cursos = [.. calculo.Ofertas.SelectMany(oferta => oferta.Participacoes
            .Where(p => p.InscricaoId == inscricao.InscricaoId)
            .Select(p => Curso(oferta, p, inscricao.TemVaga, calculo.Situacao == SituacaoDoCalculo.Concluido)))
            .OrderBy(static curso => curso.NumeroDaOpcao)];
        return cursos.Count > 0 ? cursos : throw new InvalidOperationException("A inscrição do cálculo não tem participação em curso.");
    }

    private static ResultadoDaPessoaNoCurso Curso(OfertaDoCalculo oferta, ParticipacaoNoCalculo participacao, bool temVaga, bool concluido)
    {
        PessoaDoCurso pessoa = ListaDasPessoasDoCurso.PessoaDe(participacao, temVaga);
        return new(pessoa.NumeroDaOpcao, oferta.OfertaCursoOrigemId, ListaDasPessoasDoCurso.SituacaoDe(pessoa, concluido), pessoa.Vaga?.ModalidadeDaVaga);
    }

    private async Task<ParecerDaPessoaNaClassificacao?> ParecerAsync(Guid processoId, Guid calculoId, Guid inscricaoId, CancellationToken ct)
    {
        IQueryable<ParecerDaClassificacao> pareceres = context.PareceresDaClassificacao.AsNoTracking();
        ParecerDaClassificacao? parecer = await pareceres.Include(static p => p.ItensDescumpridos)
            .SingleOrDefaultAsync(p => p.ProcessoSeletivoId == processoId && p.CalculoId == calculoId && p.InscricaoId == inscricaoId
                && !pareceres.Any(outro => outro.SubstituiId == p.Id && outro.InscricaoId == inscricaoId), ct).ConfigureAwait(false);
        return parecer is null ? null : new(parecer.VersaoConfiguracaoId, parecer.BancaId, parecer.MotivoId,
            [.. parecer.ItensDescumpridos.OrderBy(static item => item.Ordem).Select(static item => item.Item)], parecer.TextoComplementar);
    }
}
