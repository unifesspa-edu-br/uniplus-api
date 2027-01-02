namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SubstituicaoComDesignacaoExistente(AtuacoesDaSubstitutaNasBancas atuacoes,
    ICifradorDeTextoSensivel cifrador, AutoriaDoAto autoria, EscolhaNaPortaria escolhas, ImpedimentoDaSubstituta impedimento)
{
    internal async Task<Result<SubstituicaoNaBanca>> PrepararAsync(RegistrarSubstituicaoNaBancaCommand comando,
        ComposicaoDaBanca composicao, CancellationToken cancellationToken)
    {
        DateTimeOffset instante = autoria.Agora();
        Guid substituta = comando.Substituta.DesignacaoId!.Value;
        Result<AtuacaoEmBancaParalela.Contexto?> paralelas = await atuacoes.LerAsync(comando, composicao, cancellationToken).ConfigureAwait(false);
        if (paralelas.IsFailure) { return Result<SubstituicaoNaBanca>.Failure(paralelas.Error!); }
        Result<PeriodoDaSubstituicao> conferencia = composicao.ConferirSubstituicao(comando.SubstituidaId,
            substituta, comando.Dados.Inicio, comando.Dados.Fim, comando.Dados.Motivo, paralelas.Value);
        List<FieldError> erros = [.. await ConferirSubstitutaAsync(comando, composicao, substituta, cancellationToken).ConfigureAwait(false),
            .. conferencia.IsFailure ? conferencia.Errors : []];
        if (erros.Count > 0) { return Result<SubstituicaoNaBanca>.ValidationFailure(erros); }
        TextoSensivelCifrado cifrado = await cifrador.CifrarAsync(TextoSensivel.Criar(comando.Dados.Motivo), cancellationToken).ConfigureAwait(false);
        return composicao.RegistrarSubstituicao(comando.SubstituidaId, substituta, conferencia.Value!, autoria.Autora(), cifrado, instante);
    }

    // Substituta que não está na composição é recusada pelas regras da composição.
    private async Task<IReadOnlyList<FieldError>> ConferirSubstitutaAsync(RegistrarSubstituicaoNaBancaCommand comando,
        ComposicaoDaBanca composicao, Guid substituta, CancellationToken cancellationToken) =>
        composicao.Designacoes.FirstOrDefault(d => d.Id == substituta) is { } designacao
            ? [.. await escolhas.ConferirTermoAsync(comando.ProcessoId, designacao, "designacaoSubstitutaId", cancellationToken).ConfigureAwait(false),
                .. await impedimento.ConferirAsync(comando.ProcessoId, comando.BancaId, designacao.Pessoa, cancellationToken).ConfigureAwait(false)]
            : [];
}
