namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SubstituicaoComDesignacaoExistente(AtuacoesDaSubstitutaNasBancas atuacoes,
    ICifradorDeTextoSensivel cifrador, AutoriaDoAto autoria)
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
        if (conferencia.IsFailure) { return Result<SubstituicaoNaBanca>.ValidationFailure(conferencia.Errors); }
        TextoSensivelCifrado cifrado = await cifrador.CifrarAsync(TextoSensivel.Criar(comando.Dados.Motivo), cancellationToken).ConfigureAwait(false);
        return composicao.RegistrarSubstituicao(comando.SubstituidaId, substituta, conferencia.Value!, autoria.Autora(), cifrado, instante);
    }
}
