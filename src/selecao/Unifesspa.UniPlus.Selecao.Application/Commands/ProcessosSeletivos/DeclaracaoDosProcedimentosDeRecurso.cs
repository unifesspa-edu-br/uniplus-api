namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.MotivosDeDecisao;
using Domain.ProcessosSeletivos.Recursos;
using Domain.ValueObjects;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Monta os procedimentos de recurso que uma fase ou uma etapa declara a partir da entrada: o tipo de decisão do vocabulário, o
/// alvo e a regra resolvida no catálogo, e depois os confere contra o lugar que os declara. As recusas se acumulam por
/// posição de entrada e a referência da regra sai dos valores resolvidos do catálogo, nunca ecoados do payload.
/// </summary>
internal sealed class DeclaracaoDosProcedimentosDeRecurso(
    Func<string, string, CancellationToken, Task<RegraCatalogo?>> lerRegra,
    CodigosDoProcedimentoDeRecurso codigos)
{
    public async Task<Result<ProcedimentosDeRecurso>> DeclararAsync(
        IReadOnlyList<ProcedimentoDeRecursoInput>? entradas,
        ContextoDosProcedimentosDeRecurso contexto,
        string campo,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ProcedimentoLido> lidos = await DeclararProcedimentosAsync(entradas, campo, cancellationToken).ConfigureAwait(false);
        ProcedimentoDeRecursoInformado[] informados = [.. lidos.Select(static lido => lido.Informado)];
        List<FieldError> recusas = [.. lidos.SelectMany(static lido => lido.Recusas)];
        recusas.AddRange(ConferenciaDosProcedimentosDeRecurso.Faltas(informados, contexto, codigos, campo));

        return recusas.Count > 0
            ? Result<ProcedimentosDeRecurso>.ValidationFailure(recusas)
            : Result<ProcedimentosDeRecurso>.Success(ProcedimentosDeRecurso.De([.. informados.Select(static i => i.Declarado!)]));
    }

    private async Task<IReadOnlyList<ProcedimentoLido>> DeclararProcedimentosAsync(
        IReadOnlyList<ProcedimentoDeRecursoInput>? entradas, string campo, CancellationToken cancellationToken)
    {
        List<ProcedimentoLido> lidos = [];
        for (int posicao = 0; posicao < (entradas?.Count ?? 0); posicao++)
        {
            lidos.Add(await DeclararProcedimentoAsync(entradas![posicao], $"{campo}[{posicao}]", cancellationToken).ConfigureAwait(false));
        }

        return lidos;
    }

    private async Task<ProcedimentoLido> DeclararProcedimentoAsync(
        ProcedimentoDeRecursoInput entrada, string campo, CancellationToken cancellationToken)
    {
        TipoMotivoDeDecisao? tipo = CatalogoDe<TipoMotivoDeDecisao>.TentarObter(entrada.TipoDeDecisao, out TipoMotivoDeDecisao lido) ? lido : null;
        Result<AlvoDoProcedimentoDeRecurso?> alvo = Alvo(entrada.Alvo, campo);
        Result<ReferenciaRegra> regra = await ReferenciaAsync(entrada, campo, cancellationToken).ConfigureAwait(false);
        ReferenciaRegra? regraAceita = regra.IsSuccess ? regra.Value : null;
        ProcedimentoDeRecursoInformado informado = alvo.IsSuccess
            ? ProcedimentoDeRecursoInformado.De(tipo, alvo.Value, regraAceita)
            : ProcedimentoDeRecursoInformado.ComAlvoRecusado(tipo, regraAceita);

        return new(informado, [.. RecusaDoTipoDeDecisao(tipo is not null, campo), .. alvo.Errors, .. regra.Errors]);
    }

    /// <summary>O procedimento como a leitura da entrada o deixou e as recusas dessa leitura.</summary>
    private sealed record ProcedimentoLido(ProcedimentoDeRecursoInformado Informado, IReadOnlyList<FieldError> Recusas);

    private static IEnumerable<FieldError> RecusaDoTipoDeDecisao(bool tipoValido, string campo) =>
        tipoValido ? [] : [new FieldError($"{campo}.tipoDeDecisao", TipoDoMotivoInformado.TipoForaDoVocabulario())];

    private Result<AlvoDoProcedimentoDeRecurso?> Alvo(AlvoDoProcedimentoDeRecursoInput? entrada, string campo) => entrada switch
    {
        null => Result<AlvoDoProcedimentoDeRecurso?>.Success(null),
        { ItemDeAvaliacaoId: { } item, AreaDoEnem: var area } when string.IsNullOrWhiteSpace(area) =>
            Result<AlvoDoProcedimentoDeRecurso?>.Success(AlvoDoProcedimentoDeRecurso.DoItem(item)),
        { ItemDeAvaliacaoId: null, AreaDoEnem: { } area } when !string.IsNullOrWhiteSpace(area) =>
            Result<AlvoDoProcedimentoDeRecurso?>.Success(AlvoDoProcedimentoDeRecurso.DaArea(area)),
        _ => AlvoSemUmUnicoDestino(campo),
    };

    private Result<AlvoDoProcedimentoDeRecurso?> AlvoSemUmUnicoDestino(string campo) =>
        Result<AlvoDoProcedimentoDeRecurso?>.ValidationFailure([new($"{campo}.alvo", new DomainError(
            codigos.AlvoInexistente,
            "Informe o item de avaliação ou a área do ENEM como alvo do procedimento, e só um dos dois."))]);

    // A referência é montada a partir dos valores RESOLVIDOS do catálogo, nunca ecoados do payload, e a recusa é de
    // validação, nunca exceção: catálogo que não respondeu chega aqui com código em branco, e o cliente precisa da
    // mensagem, não de um 500.
    private async Task<Result<ReferenciaRegra>> ReferenciaAsync(
        ProcedimentoDeRecursoInput entrada, string campo, CancellationToken cancellationToken)
    {
        RegraCatalogo? regra = string.IsNullOrWhiteSpace(entrada.RegraCodigo) || string.IsNullOrWhiteSpace(entrada.RegraVersao)
            ? null
            : await lerRegra(entrada.RegraCodigo, entrada.RegraVersao, cancellationToken).ConfigureAwait(false);

        return regra is { Tipo: TipoRegra.RegraProcedimentoRecurso }
            ? Result<ReferenciaRegra>.Success(regra.Referencia())
            : Result<ReferenciaRegra>.ValidationFailure([new($"{campo}.regra", ConferenciaDosProcedimentosDeRecurso.ProcedimentoForaDoCatalogo(codigos))]);
    }
}
