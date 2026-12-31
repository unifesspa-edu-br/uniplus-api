namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Registra os parâmetros com a primeira banca bloqueada. A gravação vale nas discussões não iniciadas; os demais parâmetros não alteram entrevistas marcadas.
/// </summary>
public sealed class DefinirParametrosDaEntrevistaCommandHandler(
    AcessoAoCadastroDasBancas acesso, IComposicaoDaBancaRepository composicoes, IParametrosDaEntrevistaRepository parametros,
    AutoriaDoAto autoria, IUnitOfWork unidade, IAgendaDasBancasRepository agenda)
{
    public async Task<(Result<RevisaoDoRegistro> Resposta, IEnumerable<object> Mensagens)> Handle(DefinirParametrosDaEntrevistaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<AnaliseComBancas> analise = await acesso.ExigirNaAnaliseAsync(comando.Lugar, cancellationToken).ConfigureAwait(false);
        return analise.IsFailure
            ? (Result<RevisaoDoRegistro>.Failure(analise.Error!), [])
            : await ConferirEDefinirAsync(comando, analise.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result<RevisaoDoRegistro> Resposta, IEnumerable<object> Mensagens)> ConferirEDefinirAsync(
        DefinirParametrosDaEntrevistaCommand comando, AnaliseComBancas analise, CancellationToken cancellationToken)
    {
        (Guid processo, Guid banca) = (comando.Lugar.ProcessoId, comando.Lugar.BancaDeclaradaId);
        await composicoes.TravarParaEncaminharAsync(processo, [banca], cancellationToken).ConfigureAwait(false);
        DefinicaoDosParametrosDaEntrevista? ultima = await parametros.ObterUltimaAsync(processo, banca, cancellationToken).ConfigureAwait(false);
        Result<ParametrosDaEntrevista> conferidos = Conferir(comando, analise, ultima);
        return conferidos.IsFailure
            ? (Result<RevisaoDoRegistro>.ValidationFailure(conferidos.Errors), [])
            : await DefinirAsync(comando.Lugar, analise, ultima, conferidos.Value!, cancellationToken).ConfigureAwait(false);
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

    private async Task<(Result<RevisaoDoRegistro>, IEnumerable<object>)> DefinirAsync(
        LugarDaAnalise lugar, AnaliseComBancas analise, DefinicaoDosParametrosDaEntrevista? ultima, ParametrosDaEntrevista novos, CancellationToken cancellationToken)
    {
        if (ultima?.MudaPara(novos) == false)
        {
            return (Result<RevisaoDoRegistro>.Success(RevisaoDa(ultima)), []);
        }

        DefinicaoDosParametrosDaEntrevista definicao = DefinicaoDosParametrosDaEntrevista.Registrar(
            lugar.ProcessoId, lugar.BancaDeclaradaId, ultima, novos, autoria.AutoraComNome(), autoria.Agora());
        parametros.Adicionar(definicao);
        List<object> mensagens = [];
        if ((ultima?.DiscussaoGravada ?? true) != (novos.DiscussaoGravada ?? true))
            await PedirSalasAsync(lugar, analise, mensagens, cancellationToken).ConfigureAwait(false);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return (Result<RevisaoDoRegistro>.Success(RevisaoDa(definicao)), mensagens);
    }

    private async Task PedirSalasAsync(LugarDaAnalise lugar, AnaliseComBancas analise, List<object> mensagens, CancellationToken cancellationToken)
    {
        Guid[] bancas = [.. analise.Bancas.Select(static banca => banca.Id)];
        IReadOnlyList<SessaoAgendada> sessoes = await agenda.ListarSessoesFuturasComSalasAsync(
            lugar.ProcessoId, bancas, autoria.Agora(), cancellationToken).ConfigureAwait(false);
        foreach (SessaoAgendada sessao in sessoes.Where(static sessao => sessao.Salas is { Canceladas: false }))
            PedidosDeAtualizacaoDasSalas.Pedir(sessao, true, mensagens);
    }

    private static RevisaoDoRegistro RevisaoDa(DefinicaoDosParametrosDaEntrevista? definicao) => definicao?.ComoRevisao() ?? RevisaoDoRegistro.SemRegistro;
}
