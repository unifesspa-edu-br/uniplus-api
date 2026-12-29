namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConferenciaDasPendenciasDaBanca(
    IAvaliacoesDaConvocacaoRepository avaliacoes, IJulgamentosDeRecurso julgamentos,
    IReexamesDosRecursos reexames, IAgendaDasBancasRepository agenda, AutoriaDoAto autoria)
{
    // As contagens acontecem sempre, para a recusa dizer de uma vez tudo o que falta.
    public async Task<Result> ConferirAsync(CadastroDaBanca cadastro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cadastro);
        int pessoas = await avaliacoes.ContarSemResultadoNaBancaAsync(cadastro.Id, cancellationToken).ConfigureAwait(false);
        int doJulgamento = await julgamentos
            .ContarSemDecisaoNaBancaAsync(cadastro.ProcessoSeletivoId, cadastro.Id, cancellationToken).ConfigureAwait(false);
        int doReexame = await reexames.ContarSemConclusaoNaBancaAsync(cadastro.Id, cancellationToken).ConfigureAwait(false);
        int marcadas = await agenda.ContarSessoesMarcadasAsync(cadastro.Id, autoria.Agora(), cancellationToken).ConfigureAwait(false);
        return pessoas == 0 && doJulgamento == 0 && doReexame == 0 && marcadas == 0
            ? Result.Success()
            : Result.Failure(CadastroDaBancaErrors.BancaComPendencias(pessoas, doJulgamento, doReexame, marcadas));
    }
}
