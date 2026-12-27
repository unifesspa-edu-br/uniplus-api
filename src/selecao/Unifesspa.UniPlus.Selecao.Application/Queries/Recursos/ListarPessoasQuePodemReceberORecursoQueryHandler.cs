namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Wolverine.Attributes;

/// <summary>
/// A quem o recurso pode ser passado. O acesso ao ato já foi decidido na borda. Nada trava o processo: a pessoa escolhida é
/// conferida de novo na atribuição.
/// </summary>
public static class ListarPessoasQuePodemReceberORecursoQueryHandler
{
    [NonTransactional]
    public static async Task<Result<IReadOnlyList<PessoaQuePodeReceberORecursoDto>>> Handle(
        ListarPessoasQuePodemReceberORecursoQuery query, IJulgamentosDeRecurso julgamentos, MontagemDaAtuacaoNoJulgamento montagem,
        ConferenciaDoDestino doDestino, IComposicaoDaBancaRepository composicoes, TimeProvider relogio,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(doDestino);
        ArgumentNullException.ThrowIfNull(composicoes);
        ArgumentNullException.ThrowIfNull(relogio);
        JulgamentoDeRecurso? julgamento = await julgamentos
            .ObterAsync(query.ProcessoSeletivoId, query.AtoAutorizado.Vinculos.BancaId, query.JulgamentoId, cancellationToken).ConfigureAwait(false);
        return julgamento is null
            ? Result<IReadOnlyList<PessoaQuePodeReceberORecursoDto>>.Failure(JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado())
            : await ResponderAsync(julgamento, query.AtoAutorizado.Vinculos.BancaId, montagem, doDestino, composicoes, relogio.GetUtcNow(),
                cancellationToken).ConfigureAwait(false);
    }

    // A banca que não pode julgar o recurso recebe a resposta de quem não tem permissão.
    private static async Task<Result<IReadOnlyList<PessoaQuePodeReceberORecursoDto>>> ResponderAsync(JulgamentoDeRecurso julgamento,
        Guid bancaId, MontagemDaAtuacaoNoJulgamento montagem, ConferenciaDoDestino doDestino, IComposicaoDaBancaRepository composicoes,
        DateTimeOffset agora, CancellationToken cancellationToken)
    {
        CondicoesDoJulgamento condicoes = await montagem.MontarAsync(julgamento, bancaId, agora, cancellationToken).ConfigureAwait(false);
        if (condicoes.BancaImpedida) { return Result<IReadOnlyList<PessoaQuePodeReceberORecursoDto>>.Failure(AcessoAoProcesso.NaoEncontrado()); }

        return Result<IReadOnlyList<PessoaQuePodeReceberORecursoDto>>.Success(condicoes.Atuacao is { } atuacao
            ? await DestinosAsync((julgamento, atuacao), bancaId, doDestino, composicoes, agora, cancellationToken).ConfigureAwait(false)
            : []);
    }

    private static async Task<IReadOnlyList<PessoaQuePodeReceberORecursoDto>> DestinosAsync(
        (JulgamentoDeRecurso Julgamento, AtuacaoNoJulgamento Atuacao) montado, Guid bancaId, ConferenciaDoDestino doDestino,
        IComposicaoDaBancaRepository composicoes, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        (JulgamentoDeRecurso julgamento, AtuacaoNoJulgamento atuacao) = montado;
        IReadOnlyList<DesignacaoNaBanca> semInscricao = await doDestino
            .ListarSemInscricaoAsync(julgamento.ProcessoSeletivoId, bancaId, agora, cancellationToken).ConfigureAwait(false);
        ComposicaoDaBanca composicao = await composicoes.ObterDaBancaAsync(bancaId, cancellationToken).ConfigureAwait(false);
        return [.. composicao
            .IntegrantesEmExercicio([.. semInscricao.Where(destino => julgamento.PodeSerAtribuidoA(atuacao, destino))], agora)
            .Select(Pessoa)];
    }

    private static PessoaQuePodeReceberORecursoDto Pessoa(IntegranteEmExercicio integrante) =>
        new(integrante.DesignacaoId, integrante.Nome, CodigoComRotulo<FuncaoNaBanca>.De(integrante.Funcao));
}
