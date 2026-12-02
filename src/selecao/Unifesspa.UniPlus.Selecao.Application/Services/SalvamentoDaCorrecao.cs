namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;
using Kernel.Tempo;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public sealed class SalvamentoDaCorrecao(
    ConferenciaDoPedidoDoRascunho conferencia, IInscricaoRepository inscricoes,
    ICorrecaoPendenteRepository correcoes, IUnitOfWork unitOfWork, PrazoDoFormularioResolver prazo)
{
    public async Task<Result> SalvarAsync(
        PedidoDoRascunho pedido, InscricaoRequest request, PrecondicaoIfMatch precondicao, IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(userContext);
        IReadOnlyList<FieldError> recusas = await conferencia.RecusasAsync(pedido, cancellationToken).ConfigureAwait(false);
        if (recusas.Count > 0) return Result.ValidationFailure(recusas);
        int revisaoLida = pedido.Inscricao.Revisao;
        Result salvo = pedido.Inscricao.SalvarNaCorrecao(pedido.Correcoes!, SalvamentoDoRascunho.Preenchimento(pedido, request),
            pedido.Contexto.Admitidas with { NomeCivilDoLogin = userContext.NomeCompleto, NomeSocialDoLogin = userContext.NomeSocial }, precondicao);
        if (salvo.IsFailure) return salvo;
        return await ConferirEGravarAsync(pedido, revisaoLida, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirEGravarAsync(PedidoDoRascunho pedido, int revisaoLida, CancellationToken cancellationToken)
    {
        Result conferenciaDoPrazo = await ConferirPrazoAsync(pedido, cancellationToken).ConfigureAwait(false);
        if (conferenciaDoPrazo.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return conferenciaDoPrazo;
        }
        return await GravarAsync(pedido, revisaoLida, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirPrazoAsync(PedidoDoRascunho pedido, CancellationToken cancellationToken)
    {
        IReadOnlySet<string> modificados = pedido.Correcoes!.FormulariosComConteudoAlterado;
        if (modificados.Count == 0) return Result.Success();
        Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> prazos = await prazo.PrazosAsync(pedido.Inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (prazos.IsFailure) return Result.Failure(prazos.Error!);
        List<FieldError> recusas = [];
        foreach ((CodigoDoFormulario codigo, JanelaDeTempo janela) in prazos.Value!)
            if (modificados.Contains(codigo.Valor) && PrazosDeEnvioDosFormularios.RecusaDoEnvio(janela, pedido.Envio.Instante, pedido.Envio.Fuso) is { } recusa)
                recusas.Add(new FieldError(codigo.Valor, recusa));
        foreach (string codigo in modificados.Where(codigo => !prazos.Value!.Keys.Any(chave => chave.Valor == codigo)))
            recusas.Add(new FieldError(codigo, new DomainError(FormularioProcessoErrorCodes.EnvioForaDoPrazo, "Este formulário não recebe mais envios.")));
        return recusas.Count == 0 ? Result.Success() : Result.ValidationFailure(recusas);
    }

    private async Task<Result> GravarAsync(PedidoDoRascunho pedido, int revisaoLida, CancellationToken cancellationToken)
    {
        if (!await inscricoes.TentarAvancarRevisaoAsync(pedido.Inscricao.Id, revisaoLida, false, cancellationToken).ConfigureAwait(false))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(new DomainError(InscricaoErrorCodes.PrecondicaoFalhou,
                "O If-Match informado não corresponde ao estado atual da inscrição — releia e refaça a operação."));
        }
        await correcoes.GravarAsync(pedido.Correcoes!, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
