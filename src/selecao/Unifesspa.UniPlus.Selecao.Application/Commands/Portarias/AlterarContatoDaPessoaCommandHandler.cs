namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>O contato é da pessoa no processo: vale para todas as portarias em que ela consta.</summary>
public sealed class AlterarContatoDaPessoaCommandHandler(
    AcessoAsPortarias acesso,
    IPortariaDeDesignacaoRepository portarias,
    IContatoDaPessoaNoProcessoRepository contatos,
    IUnitOfWork unidade)
{
    public async Task<Result> Handle(AlterarContatoDaPessoaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<PessoaAberta> aberta = await acesso
            .AbrirPessoaAsync(comando.ProcessoId, comando.PortariaId, comando.PessoaId, cancellationToken)
            .ConfigureAwait(false);
        return aberta.IsFailure
            ? Result.Failure(aberta.Error!)
            : await ConferirAsync(comando, aberta.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirAsync(
        AlterarContatoDaPessoaCommand comando, PessoaAberta autorizada, CancellationToken cancellationToken)
    {
        PessoaDaPortaria pessoa = autorizada.Pessoa;
        Result<ContatoInformado> contato = ContatoInformado.Criar(comando.Telefone, comando.Email);
        FieldError[] recusas = pessoa.Retirada
            ? [new("pessoaId", PortariaErrors.PessoaRetirada()), .. contato.Errors]
            : [.. contato.Errors];

        return recusas.Length > 0
            ? Result.ValidationFailure(recusas)
            : await GravarAsync(comando, autorizada, contato.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> GravarAsync(
        AlterarContatoDaPessoaCommand comando, PessoaAberta autorizada, ContatoInformado contato,
        CancellationToken cancellationToken)
    {
        await contatos.GravarAsync(
            ContatoDaPessoaNoProcesso.Criar(comando.ProcessoId, autorizada.Pessoa.Pessoa, contato), cancellationToken)
            .ConfigureAwait(false);
        return await ConfirmarAsync(comando, autorizada, cancellationToken).ConfigureAwait(false);
    }

    // A retirada apaga o contato de quem sai da última portaria: com a trava, confere-se a pessoa de novo nesta.
    private async Task<Result> ConfirmarAsync(
        AlterarContatoDaPessoaCommand comando, PessoaAberta autorizada, CancellationToken cancellationToken)
    {
        await contatos.TravarAsync(comando.ProcessoId, autorizada.Pessoa.Pessoa, cancellationToken).ConfigureAwait(false);
        PessoaDaPortaria? relida = await RelidaAsync(comando, autorizada.Pessoa, cancellationToken).ConfigureAwait(false);
        Result conferida = relida is null or { Retirada: true }
            ? Result.ValidationFailure([new FieldError("pessoaId", PortariaErrors.PessoaRetirada())])
            : AcessoAsPortarias.ConferirRelida(autorizada, relida);
        if (conferida.IsSuccess)
        {
            return await SalvarAsync(cancellationToken).ConfigureAwait(false);
        }

        unidade.DescartarAlteracoesNaoSalvas();
        return conferida;
    }

    // Quem ainda não tem contato o ganha na primeira alteração, e outro pedido pode criá-lo ao mesmo tempo.
    private static bool EhConflitoDeCriacao(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) == "ux_contatos_para_portarias_pessoa";

    private async Task<PessoaDaPortaria?> RelidaAsync(
        AlterarContatoDaPessoaCommand comando, PessoaDaPortaria pessoa, CancellationToken cancellationToken)
    {
        IReadOnlyList<PortariaDeDesignacao> daPessoa = await portarias
            .ListarDaPessoaAsync(comando.ProcessoId, pessoa.Pessoa, cancellationToken).ConfigureAwait(false);
        return daPessoa.FirstOrDefault(p => p.Id == comando.PortariaId)?.Pessoas.FirstOrDefault(x => x.Id == comando.PessoaId);
    }

    // Outra alteração do mesmo contato gravou entre a leitura e esta gravação.
    private async Task<Result> SalvarAsync(CancellationToken cancellationToken)
    {
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception excecao) when (OptimisticConcurrencyViolation.Is(excecao) || EhConflitoDeCriacao(excecao))
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result.Failure(PortariaErrors.ContatoAlteradoAoMesmoTempo());
        }
    }
}
