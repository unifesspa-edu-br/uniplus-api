namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Encerra a banca com ela bloqueada pelo mesmo bloqueio de quem lhe encaminha pessoas: ou a pessoa chega antes e impede o encerramento,
/// ou espera e encontra a banca encerrada. A banca encerrada não aceita mais mudança, e por isso a que tem trabalho por fazer não se
/// encerra.
/// </summary>
public sealed class EncerrarBancaCommandHandler(
    AcessoAoCadastroDasBancas acesso, CadastroDaBancaSobTrava sobTrava, ConferenciaDasPendenciasDaBanca pendencias,
    AutoriaDoAto autoria, IUnitOfWork unidade)
{
    public async Task<Result> Handle(EncerrarBancaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<AnaliseComBancas> analise = await acesso.ExigirNaBancaAsync(comando.Banca, cancellationToken).ConfigureAwait(false);
        if (analise.IsFailure)
        {
            return Result.Failure(analise.Error!);
        }

        Result<CadastroNaRevisao> aberto = await sobTrava.AbrirAsync(comando.Banca, cancellationToken).ConfigureAwait(false);
        return aberto.IsFailure
            ? Result.Failure(aberto.Error!)
            : await EncerrarAsync(aberto.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> EncerrarAsync(CadastroNaRevisao aberto, CancellationToken cancellationToken)
    {
        Result semPendencias = await ConferirAsync(aberto.Cadastro, cancellationToken).ConfigureAwait(false);
        Result encerrada = semPendencias.IsFailure ? semPendencias : aberto.Cadastro.Encerrar(autoria.Autora(), autoria.Agora());
        if (encerrada.IsFailure)
        {
            return encerrada;
        }

        sobTrava.IncluirSeNovo(aberto);
        return await GravacaoDaComposicao.GravarAsync(unidade, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirAsync(CadastroDaBanca cadastro, CancellationToken cancellationToken)
    {
        if (cadastro.EstaEncerrada())
        {
            return Result.Failure(CadastroDaBancaErrors.BancaEncerrada());
        }

        return await pendencias.ConferirAsync(cadastro, cancellationToken).ConfigureAwait(false);
    }

}
