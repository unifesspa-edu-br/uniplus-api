namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Abre o cadastro de uma banca para mudança, com a banca bloqueada até o fim da transação. A banca do edital em que a unidade ainda não
/// mudou nada ganha um cadastro novo, que só entra na transação quando a mudança é aceita.
/// </summary>
public sealed class CadastroDaBancaSobTrava(IComposicaoDaBancaRepository composicoes, ICadastroDaBancaRepository cadastros)
{
    /// <summary>Abre o cadastro com só a banca bloqueada, para a mudança que não depende das outras.</summary>
    /// <returns>Falha com o não encontrado da banca quando o edital a retirou.</returns>
    internal Task<Result<CadastroNaRevisao>> AbrirAsync(BancaNoLugar banca, CancellationToken cancellationToken) =>
        AbrirAsync(banca, [banca.BancaId], cancellationToken);

    /// <summary>Abre o cadastro com todas as bancas da análise bloqueadas, para conferir os horários de quem atua em mais de uma.</summary>
    /// <returns>Falha com o não encontrado da banca quando o edital a retirou.</returns>
    internal Task<Result<CadastroNaRevisao>> AbrirComAAnaliseAsync(BancaNoLugar banca, AnaliseComBancas analise, CancellationToken cancellationToken) =>
        AbrirAsync(banca, [.. analise.Bancas.Select(static daAnalise => daAnalise.Id)], cancellationToken);

    private async Task<Result<CadastroNaRevisao>> AbrirAsync(BancaNoLugar banca, IReadOnlyCollection<Guid> aBloquear, CancellationToken cancellationToken)
    {
        await composicoes.TravarParaEncaminharAsync(banca.ProcessoId, aBloquear, cancellationToken).ConfigureAwait(false);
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
