namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// Lê o pedido de recurso e reúne as recusas dele. O relógio e os documentos são lidos depois das travas do processo e da inscrição. A
/// falta de documento não impede o recurso (UNI-REQ-0133), nem a do que o edital marcou como obrigatório.
/// </summary>
public sealed class ConferenciaDoRecurso(
    ConsultaDoRecursoApresentado consulta, RelogioDoEnvio relogio, DireitoDaPessoaDeRecorrer direito, IDocumentosDoRecurso documentos)
{
    public async Task<Result<PedidoDeRecurso>> LerAsync(
        Guid processoSeletivoId, Guid prazoId, RecursoRequest request, string acao, CancellationToken cancellationToken)
    {
        Result<SituacaoNoPrazo> situacao = await consulta.SituacaoTravadaAsync(processoSeletivoId, prazoId, acao, cancellationToken).ConfigureAwait(false);

        return situacao.IsFailure
            ? Result<PedidoDeRecurso>.Failure(situacao.Error!)
            : await LerCorpoAsync(situacao.Value!, request, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// As recusas do prazo, do direito de recorrer, das decisões e do formulário, juntas. A decisão que já estava no recurso continua
    /// aceita. Sem saber o que a pessoa pode contestar, nenhuma decisão é recusada por não ser contestável.
    /// </summary>
    public async Task<IReadOnlyList<FieldError>> RecusasAsync(PedidoDeRecurso pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        IReadOnlyList<DecisaoContestada> jaContestadas = pedido.Situacao.Apresentado?.DecisoesAtuais() ?? [];
        Result<IReadOnlyList<DecisaoContestada>> contestaveis = await direito
            .ConferirAsync(pedido.Situacao.Resultado, pedido.Inscricao, cancellationToken).ConfigureAwait(false);

        return
        [
            .. RecusasDoRecursoApresentado.DoPrazo(pedido.Prazo, pedido.Instante),
            .. contestaveis.IsFailure
                ? [new FieldError(null, contestaveis.Error!)]
                : RecusasDoRecursoApresentado.DasNaoContestaveis(pedido.Envio.Decisoes, [.. contestaveis.Value!, .. jaContestadas]),
            .. RecusasDoRecursoApresentado.DasDecisoes(pedido.Envio.Decisoes, jaContestadas),
            .. pedido.RecusasDoFormulario,
        ];
    }

    private async Task<Result<PedidoDeRecurso>> LerCorpoAsync(SituacaoNoPrazo situacao, RecursoRequest request, CancellationToken cancellationToken)
    {
        Result<CorpoDoRecurso> corpo = CorpoDoRecurso.De(request);
        if (corpo.IsFailure)
        {
            return Result<PedidoDeRecurso>.ValidationFailure(corpo.Errors);
        }

        Result<EnvioDasRespostas> envio = relogio.Agora();

        return envio.IsFailure
            ? Result<PedidoDeRecurso>.Failure(envio.Error!)
            : Montar(situacao, corpo.Value!, envio.Value!, await documentos
                .ListarArquivosDoPrazoAsync(situacao.Inscricao.Id, situacao.Resultado.Prazo.Id, cancellationToken).ConfigureAwait(false));
    }

    private static Result<PedidoDeRecurso> Montar(SituacaoNoPrazo situacao, CorpoDoRecurso corpo, EnvioDasRespostas envio, ArquivosDoRecurso arquivos)
    {
        Result<FormularioDoRecursoConferido> formulario = ConferenciaDoFormularioDoRecurso.Conferir(situacao.Resultado, corpo.Preenchimento, envio);

        return formulario.IsFailure
            ? Result<PedidoDeRecurso>.ValidationFailure(formulario.Errors)
            : Result<PedidoDeRecurso>.Success(new(
                situacao, new EnvioDoRecurso(corpo.Decisoes, formulario.Value!.Conteudo.ComDocumentos(arquivos.ParaAVersao())), arquivos,
                formulario.Value.Recusas, envio.Instante));
    }
}
