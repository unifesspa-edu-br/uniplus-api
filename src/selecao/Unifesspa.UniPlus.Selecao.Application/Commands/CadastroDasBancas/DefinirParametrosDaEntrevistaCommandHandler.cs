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
/// Registra os parâmetros que a unidade definiu, com a primeira banca da análise bloqueada. A entrevista já marcada continua como está.
/// </summary>
public sealed class DefinirParametrosDaEntrevistaCommandHandler(
    AcessoAoCadastroDasBancas acesso, IComposicaoDaBancaRepository composicoes, IParametrosDaEntrevistaRepository parametros,
    AutoriaDoAto autoria, IUnitOfWork unidade)
{
    public async Task<Result<RevisaoDoRegistro>> Handle(DefinirParametrosDaEntrevistaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<AnaliseComBancas> analise = await acesso.ExigirNaAnaliseAsync(comando.Lugar, cancellationToken).ConfigureAwait(false);
        return analise.IsFailure
            ? Result<RevisaoDoRegistro>.Failure(analise.Error!)
            : await ConferirEDefinirAsync(comando, analise.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<RevisaoDoRegistro>> ConferirEDefinirAsync(
        DefinirParametrosDaEntrevistaCommand comando, AnaliseComBancas analise, CancellationToken cancellationToken)
    {
        (Guid processo, Guid banca) = (comando.Lugar.ProcessoId, comando.Lugar.BancaDeclaradaId);
        await composicoes.TravarParaEncaminharAsync(processo, [banca], cancellationToken).ConfigureAwait(false);
        DefinicaoDosParametrosDaEntrevista? ultima = await parametros.ObterUltimaAsync(processo, banca, cancellationToken).ConfigureAwait(false);
        Result<ParametrosDaEntrevista> conferidos = Conferir(comando, analise, ultima);
        return conferidos.IsFailure
            ? Result<RevisaoDoRegistro>.ValidationFailure(conferidos.Errors)
            : Result<RevisaoDoRegistro>.Success(
                await DefinirAsync(comando.Lugar, ultima, conferidos.Value!, cancellationToken).ConfigureAwait(false));
    }

    // Só a revisão desatualizada interrompe: as demais recusas saem juntas.
    private static Result<ParametrosDaEntrevista> Conferir(
        DefinirParametrosDaEntrevistaCommand comando, AnaliseComBancas analise, DefinicaoDosParametrosDaEntrevista? ultima)
    {
        Result atualizada = RevisaoDa(ultima).Conferir(comando.Precondicao);
        if (atualizada.IsFailure)
        {
            return Result<ParametrosDaEntrevista>.ValidationFailure(atualizada.Errors);
        }

        Result<ParametrosDaEntrevista> informados = ParametrosDaEntrevista.Conferir(
            comando.DuracaoEmMinutos, comando.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos, comando.ToleranciaDeAtrasoDaBancaEmMinutos,
            comando.AntecedenciaMinimaDeAvisoEmHoras, comando.DiscussaoGravada);
        FieldError[] recusas = [.. analise.RecusasDosParametrosDaEntrevista(), .. informados.Errors];
        return recusas.Length > 0 ? Result<ParametrosDaEntrevista>.ValidationFailure(recusas) : informados;
    }

    private async Task<RevisaoDoRegistro> DefinirAsync(
        LugarDaAnalise lugar, DefinicaoDosParametrosDaEntrevista? ultima, ParametrosDaEntrevista novos, CancellationToken cancellationToken)
    {
        if (ultima?.MudaPara(novos) == false)
        {
            return RevisaoDa(ultima);
        }

        DefinicaoDosParametrosDaEntrevista definicao = DefinicaoDosParametrosDaEntrevista.Registrar(
            lugar.ProcessoId, lugar.BancaDeclaradaId, ultima, novos, autoria.AutoraComNome(), autoria.Agora());
        parametros.Adicionar(definicao);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return RevisaoDa(definicao);
    }

    private static RevisaoDoRegistro RevisaoDa(DefinicaoDosParametrosDaEntrevista? definicao) => definicao?.ComoRevisao() ?? RevisaoDoRegistro.SemRegistro;
}
