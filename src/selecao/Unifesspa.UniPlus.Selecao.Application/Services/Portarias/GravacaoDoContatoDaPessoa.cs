namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class GravacaoDoContatoDaPessoa(
    IPortariaDeDesignacaoRepository portarias, IContatoDaPessoaNoProcessoRepository contatos, IUnitOfWork unidade)
{
    // A retirada apaga o contato de quem sai da última portaria: com a trava, confere-se a pessoa de novo nesta.
    internal async Task<Result> ConfirmarAsync(
        Guid processoId, PessoaAberta aberta, Func<CancellationToken, Task<Result>> gravar, CancellationToken cancellationToken)
    {
        await contatos.TravarAsync(processoId, aberta.Pessoa.Pessoa, cancellationToken).ConfigureAwait(false);
        PessoaDaPortaria? relida = await RelidaAsync(processoId, aberta, cancellationToken).ConfigureAwait(false);
        Result conferida = relida is null or { Retirada: true }
            ? Result.ValidationFailure([new FieldError("pessoaId", PortariaErrors.PessoaRetirada())])
            : AcessoAsPortarias.ConferirRelida(aberta, relida);
        if (conferida.IsFailure)
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return conferida;
        }

        Result gravada = await gravar(cancellationToken).ConfigureAwait(false);
        return gravada.IsFailure ? gravada : await SalvarAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<PessoaDaPortaria?> RelidaAsync(Guid processoId, PessoaAberta aberta, CancellationToken cancellationToken)
    {
        IReadOnlyList<PortariaDeDesignacao> portariasDaPessoa = await portarias
            .ListarDaPessoaAsync(processoId, aberta.Pessoa.Pessoa, cancellationToken).ConfigureAwait(false);
        return portariasDaPessoa.FirstOrDefault(p => p.Id == aberta.Portaria.Id)?.Pessoas.FirstOrDefault(p => p.Id == aberta.Pessoa.Id);
    }

    // Outro pedido alterou o mesmo contato, ou criou o primeiro da pessoa, entre a leitura e esta gravação.
    private async Task<Result> SalvarAsync(CancellationToken cancellationToken)
    {
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception excecao) when (OptimisticConcurrencyViolation.Is(excecao) ||
            ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) == "ux_contatos_para_portarias_pessoa")
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result.Failure(PortariaErrors.ContatoAlteradoAoMesmoTempo());
        }
    }
}
