namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Muda o cadastro com a banca bloqueada: a revisão é conferida depois do bloqueio, e quem chega em segundo lugar vê a mudança do
/// primeiro. Entrevista já marcada não impede mudar os períodos.
/// </summary>
public sealed class AlterarCadastroDaBancaCommandHandler(
    AcessoAoCadastroDasBancas acesso, CadastroDaBancaSobTrava sobTrava, ICadastroDaBancaRepository cadastros,
    AutoriaDoAto autoria, IUnitOfWork unidade)
{
    public async Task<Result<RevisaoDoRegistro>> Handle(AlterarCadastroDaBancaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<AnaliseComBancas> analise = await acesso.ExigirNaBancaAsync(comando.Banca, cancellationToken).ConfigureAwait(false);
        if (analise.IsFailure)
        {
            return Result<RevisaoDoRegistro>.Failure(analise.Error!);
        }

        Result<CadastroNaRevisao> aberto = await sobTrava.AbrirAsync(comando.Banca, cancellationToken).ConfigureAwait(false);
        return aberto.IsFailure
            ? Result<RevisaoDoRegistro>.Failure(aberto.Error!)
            : await AlterarAsync(comando, analise.Value!, aberto.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<RevisaoDoRegistro>> AlterarAsync(
        AlterarCadastroDaBancaCommand comando, AnaliseComBancas analise, CadastroNaRevisao aberto, CancellationToken cancellationToken)
    {
        Result atualizada = aberto.Revisao.Conferir(comando.Precondicao);
        Result alterado = atualizada.IsFailure ? atualizada : aberto.Cadastro.Alterar(
            comando.Dados with { FaseOrganizadaEmChamadas = analise.FaseOrganizadaEmChamadas }, autoria.AutoraComNome(), autoria.Agora());
        if (alterado.IsFailure)
        {
            return Result<RevisaoDoRegistro>.ValidationFailure(alterado.Errors);
        }

        sobTrava.IncluirSeNovo(aberto);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<RevisaoDoRegistro>.Success(cadastros.ObterRevisao(aberto.Cadastro));
    }
}
