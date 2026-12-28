namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>Dá outro arquivo à pessoa cujo termo falta ou foi recusado, e o envia para verificação.</summary>
public sealed class TrocarTermoDaPessoaCommandHandler(
    AcessoAsPortarias acesso,
    IProcessoSeletivoRepository processos,
    IPortariaDeDesignacaoRepository portarias,
    ITermoAssinadoDaBancaRepository termos,
    AutoriaDoAto autoria,
    IUnitOfWork unidade)
{
    public async Task<(Result Resposta, IEnumerable<object> Mensagens)> Handle(
        TrocarTermoDaPessoaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<PessoaAberta> aberta = await acesso
            .AbrirPessoaAsync(comando.ProcessoId, comando.PortariaId, comando.PessoaId, cancellationToken)
            .ConfigureAwait(false);

        return aberta.IsFailure
            ? (Result.Failure(aberta.Error!), [])
            : await TrocarAsync(comando, aberta.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result, IEnumerable<object>)> TrocarAsync(
        TrocarTermoDaPessoaCommand comando, PessoaAberta autorizada, CancellationToken cancellationToken)
    {
        await processos.TravarParaLeituraAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        PortariaDeDesignacao? portaria = await portarias
            .ObterParaAlteracaoAsync(comando.ProcessoId, comando.PortariaId, cancellationToken).ConfigureAwait(false);
        PessoaDaPortaria? pessoa = portaria?.Pessoas.FirstOrDefault(p => p.Id == comando.PessoaId);

        Result conferida = AcessoAsPortarias.ConferirRelida(autorizada, pessoa);

        return conferida.IsFailure
            ? (conferida, [])
            : await GravarAsync(comando, portaria!, pessoa!, cancellationToken).ConfigureAwait(false);
    }

    // Todas as conferências vêm antes da primeira mudança: a recusa não deixa nada para ser gravado.
    private async Task<(Result, IEnumerable<object>)> GravarAsync(
        TrocarTermoDaPessoaCommand comando, PortariaDeDesignacao portaria, PessoaDaPortaria pessoa,
        CancellationToken cancellationToken)
    {
        TermoAssinadoDaBanca? atual = pessoa.TermoId is Guid id
            ? await termos.ObterAsync(id, cancellationToken).ConfigureAwait(false)
            : null;
        TermoAssinadoDaBanca? novo = await termos.ObterParaMutacaoAsync(comando.Termo.Id, cancellationToken).ConfigureAwait(false);
        // O mesmo instante confere o envio e o registra: o prazo não vence entre uma coisa e outra.
        DateTimeOffset agora = autoria.Agora();
        Result conferido = Conferir(portaria, pessoa, atual, novo, (comando.Termo.ETag, agora));
        if (conferido.IsFailure)
        {
            return (conferido, []);
        }

        return await AplicarAsync(portaria, pessoa, (atual, novo!), (comando.Termo.ETag, agora), cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result, IEnumerable<object>)> AplicarAsync(
        PortariaDeDesignacao portaria, PessoaDaPortaria pessoa, (TermoAssinadoDaBanca? Atual, TermoAssinadoDaBanca Novo) termo,
        (string? ETag, DateTimeOffset Instante) envio, CancellationToken cancellationToken)
    {
        _ = portaria.TrocarTermo(pessoa.Id, termo.Novo.Id, termo.Atual);
        _ = termo.Novo.EnviarParaVerificacao(portaria.Id, pessoa.Pessoa, envio.ETag, envio.Instante);
        portarias.MarcarAlterada(portaria);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        PedidoDeVerificacaoDeArquivo pedido = PedidoDeVerificacaoDoArquivoEnviado.De(termo.Novo, DestinoDoResultado.TermosDaBanca);
        return (Result.Success(), [pedido, new ConferirVerificacaoDoTermo(termo.Novo.Id)]);
    }

    private static Result Conferir(
        PortariaDeDesignacao portaria, PessoaDaPortaria pessoa, TermoAssinadoDaBanca? atual, TermoAssinadoDaBanca? novo,
        (string? ETag, DateTimeOffset Instante) envio)
    {
        FieldError[] recusas = [.. DaPessoa(pessoa, atual), .. DoArquivo(portaria, novo, envio)];

        return recusas.Length > 0 ? Result.ValidationFailure(recusas) : Result.Success();
    }

    private static IEnumerable<FieldError> DaPessoa(PessoaDaPortaria pessoa, TermoAssinadoDaBanca? atual)
    {
        if (pessoa.Retirada)
        {
            yield return new("pessoaId", PortariaErrors.PessoaRetirada());
        }

        if (atual is { PodeSerSubstituido: false })
        {
            yield return new("id", PortariaErrors.TermoNaoSubstituivel());
        }
    }

    private static IEnumerable<FieldError> DoArquivo(
        PortariaDeDesignacao portaria, TermoAssinadoDaBanca? novo, (string? ETag, DateTimeOffset Instante) envio) =>
        novo is null || novo.ConferirEnvio(portaria.Id, envio.ETag, envio.Instante).IsFailure
            ? [new FieldError("id", PortariaErrors.TermoInvalido())]
            : [];
}
