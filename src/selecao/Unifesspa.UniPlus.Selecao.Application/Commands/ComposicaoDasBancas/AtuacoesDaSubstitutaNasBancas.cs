namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Atuacao = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Atuacao;
using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;
using Contexto = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Contexto;

/// <summary>
/// Reúne o que a pessoa substituta faz nas outras bancas do processo, com o lugar, o tipo e as modalidades de cada banca lidos
/// da configuração publicada vigente, para a conferência das bancas paralelas.
/// </summary>
public sealed class AtuacoesDaSubstitutaNasBancas(IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope codecs, IAtuacoesDaPessoaNasBancas atuacoes)
{
    /// <summary>O contexto a conferir, ou nulo quando não há o que conferir: substituta ou período inválidos, ou nenhuma atuação em outra banca.</summary>
    internal async Task<Result<Contexto?>> LerAsync(RegistrarSubstituicaoNaBancaCommand comando, ComposicaoDaBanca composicao,
        CancellationToken cancellationToken)
    {
        DesignacaoNaBanca? substituta = composicao.Designacoes.FirstOrDefault(d => d.Id == comando.Substituta.DesignacaoId);
        if (substituta is null || !PeriodoDaSubstituicao.EhValido(comando.Dados.Inicio, comando.Dados.Fim)) { return Result<Contexto?>.Success(null); }
        IReadOnlyList<AtuacaoDaPessoaEmBanca> lidas = await atuacoes.ObterEmOutrasBancasAsync(comando.ProcessoId, comando.BancaId,
            substituta.Pessoa, PeriodoDaSubstituicao.Criar(comando.Dados.Inicio, comando.Dados.Fim), cancellationToken).ConfigureAwait(false);
        return lidas.Count == 0 ? Result<Contexto?>.Success(null) :
            await ResolverAsync(comando, lidas, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Contexto?>> ResolverAsync(RegistrarSubstituicaoNaBancaCommand comando,
        IReadOnlyList<AtuacaoDaPessoaEmBanca> lidas, CancellationToken cancellationToken)
    {
        Result<BancasPublicadas?> publicadas = await BancasPublicadasDoProcesso.LerAsync(processos, codecs, comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        if (publicadas.IsFailure) { return Result<Contexto?>.Failure(publicadas.Error!); }
        BancaResolvida? atual = publicadas.Value?.Bancas.Buscar(comando.BancaId);
        return Result<Contexto?>.Success(atual is null ? null :
            new Contexto(atual, [.. lidas.Select(publicadas.Value!.Bancas.AtuacaoNaBanca).OfType<Atuacao>()]));
    }
}
