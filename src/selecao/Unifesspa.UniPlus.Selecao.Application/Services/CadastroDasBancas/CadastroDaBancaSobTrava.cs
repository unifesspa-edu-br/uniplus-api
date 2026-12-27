namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Abre o cadastro de uma banca para mudança, com a banca bloqueada até o fim da transação. A banca do edital em que a unidade ainda não
/// mudou nada ganha um cadastro novo, que só entra na transação quando a mudança é aceita. A quem só encaminha às bancas, bloqueia e diz
/// quais estão encerradas.
/// </summary>
public sealed class CadastroDaBancaSobTrava(
    BloqueioDasBancasParalelas paralelas, IComposicaoDaBancaRepository composicoes, ICadastroDaBancaRepository cadastros)
{
    /// <summary>Abre o cadastro com só a banca bloqueada, para a mudança que não depende das outras.</summary>
    /// <returns>Falha com o não encontrado da banca quando o edital a retirou.</returns>
    internal async Task<Result<CadastroNaRevisao>> AbrirAsync(BancaNoLugar banca, CancellationToken cancellationToken)
    {
        await composicoes.TravarParaEncaminharAsync(banca.ProcessoId, [banca.BancaId], cancellationToken).ConfigureAwait(false);
        return await LerAsync(banca, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Abre o cadastro com a banca e as paralelas a ela bloqueadas, para conferir os horários de quem atua em mais de uma. É o mesmo
    /// bloqueio de quem confirma a composição.
    /// </summary>
    /// <returns>Falha com o não encontrado da banca quando o edital a retirou.</returns>
    internal async Task<Result<CadastroNaRevisao>> AbrirComAsParalelasAsync(BancaNoLugar banca, CancellationToken cancellationToken)
    {
        await paralelas.BloquearAsync(banca.ProcessoId, banca.BancaId, cancellationToken).ConfigureAwait(false);
        return await LerAsync(banca, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Bloqueia as bancas até o fim da transação, na ordem do identificador, e diz quais delas a unidade encerrou. O bloqueio é
    /// compartilhado: o encerramento espera, e quem encaminha ou decide na mesma banca não.
    /// </summary>
    internal async Task<IReadOnlySet<Guid>> TravarELerEncerradasAsync(
        Guid processoId, IEnumerable<Guid> bancas, CancellationToken cancellationToken)
    {
        Guid[] naOrdem = [.. bancas.Distinct().Order()];
        if (naOrdem.Length == 0) { return FrozenSet<Guid>.Empty; }
        foreach (Guid banca in naOrdem)
        {
            await composicoes.TravarParaDecidirAsync(processoId, banca, cancellationToken).ConfigureAwait(false);
        }

        return await cadastros.ListarEncerradasAsync(processoId, naOrdem, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<IReadOnlySet<Guid>> TravarExclusivamenteELerEncerradasAsync(
        Guid processoId, IEnumerable<Guid> bancas, CancellationToken cancellationToken)
    {
        Guid[] naOrdem = [.. bancas.Distinct().Order()];
        if (naOrdem.Length == 0) { return FrozenSet<Guid>.Empty; }
        await composicoes.TravarParaEncaminharAsync(processoId, naOrdem, cancellationToken).ConfigureAwait(false);
        return await cadastros.ListarEncerradasAsync(processoId, naOrdem, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroNaRevisao>> LerAsync(BancaNoLugar banca, CancellationToken cancellationToken)
    {
        if (await cadastros.ObterAsync(banca.ProcessoId, banca.BancaId, cancellationToken).ConfigureAwait(false) is { } cadastro)
        {
            return Result<CadastroNaRevisao>.Success(new(cadastro, cadastros.ObterRevisao(cadastro)));
        }

        return await cadastros.ObterBancaAsync(banca.ProcessoId, banca.BancaId, cancellationToken).ConfigureAwait(false) is { } declarada
            ? Result<CadastroNaRevisao>.Success(new(CadastroDaBanca.AbrirParaDeclarada(declarada), RevisaoDoRegistro.SemRegistro))
            : Result<CadastroNaRevisao>.Failure(ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(banca.BancaId));
    }

    /// <summary>Põe na transação o cadastro que ainda não existia, depois de a mudança ser aceita.</summary>
    internal void IncluirSeNovo(CadastroNaRevisao aberto)
    {
        if (aberto.Revisao == RevisaoDoRegistro.SemRegistro)
        {
            cadastros.Adicionar(aberto.Cadastro);
        }
    }
}
