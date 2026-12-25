namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Muda o cadastro com todas as bancas da análise bloqueadas: a revisão e os horários de quem atua em mais de uma são conferidos depois
/// do bloqueio, e quem chega em segundo lugar vê a mudança do primeiro. Entrevista já marcada não impede mudar os períodos.
/// </summary>
public sealed class AlterarCadastroDaBancaCommandHandler(
    AcessoAoCadastroDasBancas acesso, CadastroDaBancaSobTrava sobTrava, ICadastroDaBancaRepository cadastros,
    LeituraDaDesignacao leitura, IResolvedorFusoInstitucional fusos, AutoriaDoAto autoria, IUnitOfWork unidade)
{
    public async Task<Result<RevisaoDoRegistro>> Handle(AlterarCadastroDaBancaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<AnaliseComBancas> analise = await acesso.ExigirNaBancaAsync(comando.Banca, cancellationToken).ConfigureAwait(false);
        if (analise.IsFailure)
        {
            return Result<RevisaoDoRegistro>.Failure(analise.Error!);
        }

        Result<CadastroNaRevisao> aberto = await sobTrava.AbrirComAAnaliseAsync(comando.Banca, analise.Value!, cancellationToken).ConfigureAwait(false);
        return aberto.IsFailure
            ? Result<RevisaoDoRegistro>.Failure(aberto.Error!)
            : await AlterarAsync(comando, analise.Value!, aberto.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<RevisaoDoRegistro>> AlterarAsync(
        AlterarCadastroDaBancaCommand comando, AnaliseComBancas analise, CadastroNaRevisao aberto, CancellationToken cancellationToken)
    {
        Result atualizada = aberto.Revisao.Conferir(comando.Precondicao);
        Result alterado = atualizada.IsFailure ? atualizada : await ConferirEMudarAsync(comando, analise, aberto.Cadastro, cancellationToken).ConfigureAwait(false);
        if (alterado.IsFailure)
        {
            return Result<RevisaoDoRegistro>.ValidationFailure(alterado.Errors);
        }

        sobTrava.IncluirSeNovo(aberto);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<RevisaoDoRegistro>.Success(cadastros.ObterRevisao(aberto.Cadastro));
    }

    private async Task<Result> ConferirEMudarAsync(
        AlterarCadastroDaBancaCommand comando, AnaliseComBancas analise, CadastroDaBanca cadastro, CancellationToken cancellationToken)
    {
        Result<IntegrantesDaBanca?> integrantes = await leitura.IntegrantesAsync(comando.Banca.ProcessoId, cadastro.Id, cancellationToken).ConfigureAwait(false);
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        return integrantes.IsFailure || fuso.IsFailure
            ? Result.Failure(integrantes.Error ?? fuso.Error!)
            : cadastro.Alterar(comando.Dados.NaAnalise(analise, fuso.Value!) with { Integrantes = integrantes.Value },
                autoria.AutoraComNome(), autoria.Agora());
    }
}
