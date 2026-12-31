namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>
/// Trava a portaria e confere o que depende do que está gravado: se a pessoa já consta e qual termo a inclusão usa. As
/// recusas saem junto com as do pedido e da conta.
/// </summary>
public sealed class ConferenciaDaInclusao(
    IProcessoSeletivoRepository processos,
    IPortariaDeDesignacaoRepository portarias,
    ITermoAssinadoDaBancaRepository termos,
    TermoAproveitavel aproveitavel,
    AcessoAsPortarias acesso,
    AutoriaDoAto autoria)
{
    internal async Task<Result<InclusaoConferida>> ConferirAsync(
        PortariaConsultada consultada, PedidoDeInclusaoNaPortaria pedido, PessoaProcurada procurada,
        CancellationToken cancellationToken)
    {
        (Guid processoId, Guid portariaId) = (consultada.Portaria.ProcessoSeletivoId, consultada.Portaria.Id);
        await processos.TravarParaLeituraAsync(processoId, cancellationToken).ConfigureAwait(false);
        PortariaDeDesignacao? travada = await portarias.ObterParaAlteracaoAsync(processoId, portariaId, cancellationToken)
            .ConfigureAwait(false);
        if (travada is null)
        {
            return Result<InclusaoConferida>.Failure(PortariaErrors.NaoEncontrada());
        }

        return await ConferirNaTravadaAsync(travada, pedido, procurada, cancellationToken).ConfigureAwait(false);
    }

    // As análises são relidas depois da trava do processo: uma retificação pode ter entrado desde a decisão de acesso.
    private async Task<Result<InclusaoConferida>> ConferirNaTravadaAsync(
        PortariaDeDesignacao travada, PedidoDeInclusaoNaPortaria pedido, PessoaProcurada procurada,
        CancellationToken cancellationToken)
    {
        Result<AnaliseAtual> atual = await AnaliseAtualAsync(travada, cancellationToken).ConfigureAwait(false);
        if (atual.IsFailure)
        {
            return Result<InclusaoConferida>.Failure(atual.Error!);
        }

        TermoDaInclusao termo = await TermoAsync(travada, atual.Value!.Todas, pedido, procurada, cancellationToken)
            .ConfigureAwait(false);
        return Juntar(travada, atual.Value.AnaliseId, procurada, termo);
    }

    private async Task<Result<AnaliseAtual>> AnaliseAtualAsync(PortariaDeDesignacao travada, CancellationToken cancellationToken)
    {
        Result<AnalisesComAcesso> aberto = await acesso
            .AbrirAsync(travada.ProcessoSeletivoId, PermissaoSelecao.BancasDesignar, cancellationToken).ConfigureAwait(false);
        if (aberto.IsFailure)
        {
            return Result<AnaliseAtual>.Failure(aberto.Error!);
        }

        AnaliseDoProcesso? analise = aberto.Value!.PelaQualAlcanca(travada);
        return analise is null
            ? Result<AnaliseAtual>.Failure(PortariaErrors.NaoEncontrada())
            : Result<AnaliseAtual>.Success(new(analise.AnaliseId, aberto.Value.Todas));
    }

    private static Result<InclusaoConferida> Juntar(
        PortariaDeDesignacao travada, Guid analiseId, PessoaProcurada procurada, TermoDaInclusao termo)
    {
        List<FieldError> recusas = [.. procurada.Recusas];
        if (procurada.Pessoa is { } pessoa && travada.Consta(pessoa))
        {
            recusas.Add(new("cpf", PortariaErrors.PessoaJaConsta()));
        }

        if (termo.Recusa is { } recusa)
        {
            recusas.Add(new("termo", recusa));
        }

        return recusas.Count > 0
            ? Result<InclusaoConferida>.ValidationFailure(recusas)
            : Result<InclusaoConferida>.Success(new(travada, analiseId, procurada.Pessoa!, procurada.Contato!, termo.Termo!, termo.EnviadoEm, procurada.EmailInstitucional!));
    }

    // Com o CPF inválido e sem arquivo não se sabe se haveria termo a aproveitar: nada se diz sobre o termo.
    private async Task<TermoDaInclusao> TermoAsync(
        PortariaDeDesignacao travada, IReadOnlyList<AnaliseDoProcesso> analises, PedidoDeInclusaoNaPortaria pedido,
        PessoaProcurada procurada, CancellationToken cancellationToken)
    {
        if (pedido.Termo is { } enviado)
        {
            return await EnviadoAsync(travada.Id, enviado, cancellationToken).ConfigureAwait(false);
        }

        if (!procurada.CpfValido)
        {
            return new(null, null, null);
        }

        TermoAssinadoDaBanca? aproveitado = procurada.Pessoa is { } pessoa
            ? await AproveitadoAsync(travada, pessoa, analises, cancellationToken).ConfigureAwait(false)
            : null;
        return new(aproveitado, null, aproveitado is null ? PortariaErrors.TermoObrigatorio() : null);
    }

    // Travado até o fim da transação: a retirada, em outra portaria, de quem o usa poderia apagá-lo. A escolha é refeita
    // depois da trava, porque a retirada que se esperou pode ter tirado a cobertura de um tipo de banca.
    private async Task<TermoAssinadoDaBanca?> AproveitadoAsync(
        PortariaDeDesignacao portaria, Domain.ValueObjects.PessoaDaBanca pessoa, IReadOnlyList<AnaliseDoProcesso> analises,
        CancellationToken cancellationToken)
    {
        TermoAssinadoDaBanca? termo = await aproveitavel.DaPessoaAsync(portaria, pessoa, analises, cancellationToken).ConfigureAwait(false);
        if (termo is null)
        {
            return null;
        }

        TermoAssinadoDaBanca? travado = await termos.ObterParaMutacaoAsync(termo.Id, cancellationToken).ConfigureAwait(false);
        TermoAssinadoDaBanca? vigente = await aproveitavel.DaPessoaAsync(portaria, pessoa, analises, cancellationToken).ConfigureAwait(false);
        return vigente?.Id == travado?.Id ? travado : null;
    }

    private async Task<TermoDaInclusao> EnviadoAsync(Guid portariaId, TermoEnviadoNaInclusao enviado, CancellationToken cancellationToken)
    {
        TermoAssinadoDaBanca? termo = await termos.ObterParaMutacaoAsync(enviado.Id, cancellationToken).ConfigureAwait(false);
        // O mesmo instante confere o envio e o registra: o prazo não vence entre uma coisa e outra.
        DateTimeOffset instante = autoria.Agora();
        DomainError? recusa = termo is null
            ? PortariaErrors.TermoInvalido()
            : termo.ConferirEnvio(portariaId, enviado.ETag, instante).Error;

        return new(termo, instante, recusa);
    }

    private sealed record AnaliseAtual(Guid AnaliseId, IReadOnlyList<AnaliseDoProcesso> Todas);

    private sealed record TermoDaInclusao(TermoAssinadoDaBanca? Termo, DateTimeOffset? EnviadoEm, DomainError? Recusa);
}

internal sealed record InclusaoConferida(
    PortariaDeDesignacao Portaria, Guid AnaliseId, Domain.ValueObjects.PessoaDaBanca Pessoa, ContatoInformado Contato,
    TermoAssinadoDaBanca Termo,
    DateTimeOffset? TermoEnviadoEm, Email EmailInstitucional)
{
    public override string ToString() => nameof(InclusaoConferida);
}
