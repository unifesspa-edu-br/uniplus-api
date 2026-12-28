namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>Retira a pessoa que não está em banca não encerrada por esta portaria; a recusa nomeia cada banca.</summary>
public sealed class RetirarPessoaDaPortariaCommandHandler(
    AcessoAsPortarias acesso,
    IProcessoSeletivoRepository processos,
    IPortariaDeDesignacaoRepository portarias,
    BancasDasPessoasDaPortaria bancas,
    RetiradaDaPessoa retirada,
    IUnitOfWork unidade)
{
    public async Task<(Result Resposta, IEnumerable<object> Mensagens)> Handle(
        RetirarPessoaDaPortariaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<PessoaAberta> aberta = await acesso
            .AbrirPessoaAsync(comando.ProcessoId, comando.PortariaId, comando.PessoaId, cancellationToken)
            .ConfigureAwait(false);

        return aberta.IsFailure
            ? (Result.Failure(aberta.Error!), [])
            : await TravarAsync(comando, aberta.Value!, cancellationToken).ConfigureAwait(false);
    }

    // As análises são relidas depois da trava do processo: uma retificação pode ter entrado desde a decisão de acesso.
    private async Task<(Result, IEnumerable<object>)> TravarAsync(
        RetirarPessoaDaPortariaCommand comando, PessoaAberta autorizada, CancellationToken cancellationToken)
    {
        await processos.TravarParaLeituraAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<AnaliseDoProcesso>> analises = await acesso.LerAsync(comando.ProcessoId, cancellationToken)
            .ConfigureAwait(false);
        if (analises.IsFailure)
        {
            return (Result.Failure(analises.Error!), []);
        }

        return await RetirarNaTravadaAsync(comando, (autorizada, analises.Value!), cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result, IEnumerable<object>)> RetirarNaTravadaAsync(
        RetirarPessoaDaPortariaCommand comando, (PessoaAberta Autorizada, IReadOnlyList<AnaliseDoProcesso> Analises) lido,
        CancellationToken cancellationToken)
    {
        PortariaDeDesignacao? portaria = await portarias
            .ObterParaAlteracaoAsync(comando.ProcessoId, comando.PortariaId, cancellationToken).ConfigureAwait(false);
        PessoaDaPortaria? pessoa = portaria?.Pessoas.FirstOrDefault(p => p.Id == comando.PessoaId);
        Result conferida = AcessoAsPortarias.ConferirRelida(lido.Autorizada, pessoa);
        if (conferida.IsFailure)
        {
            return (conferida, []);
        }

        FieldError[] recusas = await RecusasAsync(portaria!, pessoa!, lido.Analises, cancellationToken).ConfigureAwait(false);
        return recusas.Length > 0
            ? (Result.ValidationFailure(recusas), [])
            : await RetirarAsync(portaria!, pessoa!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<FieldError[]> RecusasAsync(
        PortariaDeDesignacao portaria, PessoaDaPortaria pessoa, IReadOnlyList<AnaliseDoProcesso> analises,
        CancellationToken cancellationToken)
    {
        if (pessoa.Retirada)
        {
            return [new("pessoaId", PortariaErrors.PessoaRetirada())];
        }

        ILookup<(string, string), BancaDaPessoaDto> atuais = await bancas
            .ListarAsync(portaria.ProcessoSeletivoId, [pessoa.Pessoa], analises, cancellationToken).ConfigureAwait(false);
        return [.. atuais[(pessoa.Pessoa.Emissor, pessoa.Pessoa.ContaId)]
            .Where(banca => banca.PortariaId == portaria.Id)
            .DistinctBy(banca => banca.BancaId)
            .Select(banca => new FieldError("pessoaId", PortariaErrors.PessoaEmBancaNaoEncerrada(banca.Nome)))];
    }

    private async Task<(Result, IEnumerable<object>)> RetirarAsync(
        PortariaDeDesignacao portaria, PessoaDaPortaria pessoa, CancellationToken cancellationToken)
    {
        IEnumerable<object> mensagens = await retirada.AplicarAsync(portaria, pessoa, cancellationToken).ConfigureAwait(false);
        portarias.MarcarAlterada(portaria);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return (Result.Success(), mensagens);
    }
}
