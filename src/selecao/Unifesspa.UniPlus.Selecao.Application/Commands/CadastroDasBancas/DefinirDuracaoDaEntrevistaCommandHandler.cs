namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Registra a duração que a unidade definiu, com a primeira banca da análise bloqueada. A entrevista já marcada continua como está.
/// </summary>
public sealed class DefinirDuracaoDaEntrevistaCommandHandler(
    AcessoAoCadastroDasBancas acesso, IComposicaoDaBancaRepository composicoes, IDuracaoDaEntrevistaRepository duracoes,
    AutoriaDoAto autoria, IUnitOfWork unidade)
{
    public async Task<Result<RevisaoDoRegistro>> Handle(DefinirDuracaoDaEntrevistaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<AnaliseComBancas> analise = await acesso.ExigirNaAnaliseAsync(comando.Lugar, cancellationToken).ConfigureAwait(false);
        return analise.IsFailure
            ? Result<RevisaoDoRegistro>.Failure(analise.Error!)
            : await ConferirEDefinirAsync(comando, analise.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<RevisaoDoRegistro>> ConferirEDefinirAsync(
        DefinirDuracaoDaEntrevistaCommand comando, AnaliseComBancas analise, CancellationToken cancellationToken)
    {
        (Guid processo, Guid banca) = (comando.Lugar.ProcessoId, comando.Lugar.BancaDeclaradaId);
        await composicoes.TravarParaEncaminharAsync(processo, [banca], cancellationToken).ConfigureAwait(false);
        DefinicaoDaDuracaoDaEntrevista? ultima = await duracoes.ObterUltimaAsync(processo, banca, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> recusas = Recusas(comando, analise, ultima);
        return recusas.Count > 0
            ? Result<RevisaoDoRegistro>.ValidationFailure(recusas)
            : Result<RevisaoDoRegistro>.Success(
                await DefinirAsync(comando.Lugar, ultima, comando.Minutos!.Value, cancellationToken).ConfigureAwait(false));
    }

    private static IReadOnlyList<FieldError> Recusas(
        DefinirDuracaoDaEntrevistaCommand comando, AnaliseComBancas analise, DefinicaoDaDuracaoDaEntrevista? ultima)
    {
        Result atualizada = RevisaoDa(ultima).Conferir(comando.Precondicao);
        return atualizada.IsFailure
            ? atualizada.Errors
            : [.. analise.RecusasDaDuracaoDaEntrevista(), .. DefinicaoDaDuracaoDaEntrevista.ConferirMinutos(comando.Minutos).Errors];
    }

    private async Task<RevisaoDoRegistro> DefinirAsync(
        LugarDaAnalise lugar, DefinicaoDaDuracaoDaEntrevista? ultima, int minutos, CancellationToken cancellationToken)
    {
        if (ultima?.MudaPara(minutos) == false)
        {
            return RevisaoDa(ultima);
        }

        DefinicaoDaDuracaoDaEntrevista definicao = DefinicaoDaDuracaoDaEntrevista.Registrar(
            lugar.ProcessoId, lugar.BancaDeclaradaId, ultima, minutos, autoria.AutoraComNome(), autoria.Agora());
        duracoes.Adicionar(definicao);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return RevisaoDa(definicao);
    }

    private static RevisaoDoRegistro RevisaoDa(DefinicaoDaDuracaoDaEntrevista? definicao) => definicao?.ComoRevisao() ?? RevisaoDoRegistro.SemRegistro;
}
