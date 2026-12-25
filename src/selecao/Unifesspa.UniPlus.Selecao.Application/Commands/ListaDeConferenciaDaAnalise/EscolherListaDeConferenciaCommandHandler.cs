namespace Unifesspa.UniPlus.Selecao.Application.Commands.ListaDeConferenciaDaAnalise;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Copia a lista escolhida para a análise, com a primeira banca dela bloqueada. A lista não é do edital: escolher ou trocar não o
/// retifica.
/// </summary>
public sealed class EscolherListaDeConferenciaCommandHandler(
    AcessoAoCadastroDasBancas acesso, IComposicaoDaBancaRepository composicoes, IEscolhaDaListaDeConferenciaRepository escolhas,
    IListaDeConferenciaReader listas, AutoriaDoAto autoria, IUnitOfWork unidade)
{
    public async Task<Result<RevisaoDoRegistro>> Handle(EscolherListaDeConferenciaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<AnaliseComBancas> analise = await acesso.ExigirNaAnaliseAsync(comando.Lugar, cancellationToken).ConfigureAwait(false);
        return analise.IsFailure
            ? Result<RevisaoDoRegistro>.Failure(analise.Error!)
            : await ConferirEEscolherAsync(comando, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<RevisaoDoRegistro>> ConferirEEscolherAsync(
        EscolherListaDeConferenciaCommand comando, CancellationToken cancellationToken)
    {
        (Guid processo, Guid banca) = (comando.Lugar.ProcessoId, comando.Lugar.BancaDeclaradaId);
        await composicoes.TravarParaEncaminharAsync(processo, [banca], cancellationToken).ConfigureAwait(false);
        EscolhaDaListaDeConferencia? ultima = await escolhas.ObterUltimaAsync(processo, banca, cancellationToken).ConfigureAwait(false);
        Result atualizada = RevisaoDa(ultima).Conferir(comando.Precondicao);
        if (atualizada.IsFailure)
        {
            return Result<RevisaoDoRegistro>.ValidationFailure(atualizada.Errors);
        }

        Result<ListaDeConferenciaCopiada> lista = await CopiarAsync(comando.ListaDeConferenciaId, cancellationToken).ConfigureAwait(false);
        return lista.IsFailure
            ? Result<RevisaoDoRegistro>.ValidationFailure(lista.Errors)
            : Result<RevisaoDoRegistro>.Success(await EscolherAsync(comando, ultima, lista.Value!, cancellationToken).ConfigureAwait(false));
    }

    // A lista não informada, a inexistente e a desativada levam à mesma recusa: quem escolhe faz a mesma coisa nos três casos.
    private async Task<Result<ListaDeConferenciaCopiada>> CopiarAsync(Guid? listaId, CancellationToken cancellationToken)
    {
        ListaDeConferenciaView? lista = listaId is { } id
            ? await listas.ObterAtivaPorIdAsync(id, cancellationToken).ConfigureAwait(false)
            : null;
        return lista is null ? Recusada(ListaDeConferenciaDaAnaliseErrors.Indisponivel()) : Copiar(lista);
    }

    private static Result<ListaDeConferenciaCopiada> Copiar(ListaDeConferenciaView lista) => lista.Itens.Any(static item => item.TemCondicao)
        ? Recusada(ListaDeConferenciaDaAnaliseErrors.ComCondicao())
        : Result<ListaDeConferenciaCopiada>.Success(new(lista.Id, lista.Codigo, lista.Nome,
            [.. lista.Itens.Select(static item => new ItemDaListaCopiado(ChaveLocal.Criar(item.Chave).Value!, item.Texto))]));

    private static Result<ListaDeConferenciaCopiada> Recusada(FieldError recusa) =>
        Result<ListaDeConferenciaCopiada>.ValidationFailure([recusa]);

    private async Task<RevisaoDoRegistro> EscolherAsync(EscolherListaDeConferenciaCommand comando,
        EscolhaDaListaDeConferencia? ultima, ListaDeConferenciaCopiada lista, CancellationToken cancellationToken)
    {
        if (ultima?.MudaPara(lista) == false)
        {
            return RevisaoDa(ultima);
        }

        EscolhaDaListaDeConferencia escolha = EscolhaDaListaDeConferencia.Registrar(
            comando.Lugar.ProcessoId, comando.Lugar.BancaDeclaradaId, ultima, lista, autoria.AutoraComNome(), autoria.Agora());
        escolhas.Adicionar(escolha);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return RevisaoDa(escolha);
    }

    private static RevisaoDoRegistro RevisaoDa(EscolhaDaListaDeConferencia? escolha) => escolha?.ComoRevisao() ?? RevisaoDoRegistro.SemRegistro;
}
