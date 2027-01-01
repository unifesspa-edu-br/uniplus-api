namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Cadastra a banca ao lado da primeira que o edital declara para a análise, bloqueada até a gravação. As pessoas copiadas ficam em
/// montagem, e a confirmação da banca nova confere cada uma.
/// </summary>
public sealed class CadastrarBancaCommandHandler(
    AcessoAoCadastroDasBancas acesso, IComposicaoDaBancaRepository composicoes, ICadastroDaBancaRepository cadastros,
    IResolvedorFusoInstitucional fusos, AutoriaDoAto autoria, IUnitOfWork unidade)
{
    public async Task<Result<BancaCadastradaDto>> Handle(CadastrarBancaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<AnaliseComBancas> analise = await acesso.ExigirNaAnaliseAsync(comando.Lugar, cancellationToken).ConfigureAwait(false);
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        if (analise.IsFailure || fuso.IsFailure)
        {
            return Result<BancaCadastradaDto>.Failure(analise.Error ?? fuso.Error!);
        }

        return comando.CopiarComposicaoDe is { } copiada && !analise.Value!.TemABanca(copiada)
            ? Result<BancaCadastradaDto>.Failure(ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(copiada))
            : await CadastrarAsync(comando, analise.Value!, fuso.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<BancaCadastradaDto>> CadastrarAsync(
        CadastrarBancaCommand comando, AnaliseComBancas analise, TimeZoneInfo fuso, CancellationToken cancellationToken)
    {
        (Guid processo, Guid origemId) = (comando.Lugar.ProcessoId, comando.Lugar.BancaDeclaradaId);
        await composicoes.TravarParaEncaminharAsync(processo, [origemId], cancellationToken).ConfigureAwait(false);
        if (await cadastros.ObterBancaAsync(processo, origemId, cancellationToken).ConfigureAwait(false) is not { } origem)
        {
            return Result<BancaCadastradaDto>.Failure(ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(origemId));
        }

        IdentidadeDaBanca banca = IdentidadeDaBanca.CadastrarAoLadoDe(origem);
        Result<CadastroDaBanca> cadastro = CadastroDaBanca.Cadastrar(
            banca, comando.Dados.NaAnalise(analise, fuso), autoria.AutoraComNome(), autoria.Agora());
        FieldError[] recusas = [.. await RecusasDeOutraBancaAsync(processo, analise, cancellationToken).ConfigureAwait(false), .. cadastro.Errors];
        return recusas.Length > 0
            ? Result<BancaCadastradaDto>.ValidationFailure(recusas)
            : await GravarAsync(comando, banca, cadastro.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<FieldError>> RecusasDeOutraBancaAsync(
        Guid processo, AnaliseComBancas analise, CancellationToken cancellationToken)
    {
        IReadOnlySet<Guid> encerradas = await cadastros.ListarEncerradasAsync(
            processo, [.. analise.Bancas.Select(static banca => banca.Id)], cancellationToken).ConfigureAwait(false);
        return analise.RecusasDeOutraBanca(encerradas.Contains);
    }

    private async Task<Result<BancaCadastradaDto>> GravarAsync(
        CadastrarBancaCommand comando, IdentidadeDaBanca banca, CadastroDaBanca cadastro, CancellationToken cancellationToken)
    {
        cadastros.Adicionar(banca, cadastro);
        if (comando.CopiarComposicaoDe is { } copiada)
        {
            await CopiarComposicaoAsync(comando, copiada, banca.Id, cancellationToken).ConfigureAwait(false);
        }

        Result gravacao = await GravacaoDaComposicao.GravarAsync(unidade, cancellationToken).ConfigureAwait(false);
        return gravacao.IsFailure
            ? Result<BancaCadastradaDto>.Failure(gravacao.Error!)
            : Result<BancaCadastradaDto>.Success(new(banca.Id));
    }

    private async Task CopiarComposicaoAsync(CadastrarBancaCommand comando, Guid copiada, Guid nova, CancellationToken cancellationToken)
    {
        ComposicaoDaBanca? composicao = await composicoes.ObterParaLeituraAsync(
            comando.Lugar.ProcessoId, comando.Lugar.FaseId, comando.Lugar.EtapaId, copiada, cancellationToken).ConfigureAwait(false);
        foreach (DesignacaoNaBanca designacao in composicao?.CopiarPara(nova, autoria.Agora()) ?? [])
        {
            composicoes.Adicionar(designacao);
        }
    }
}
