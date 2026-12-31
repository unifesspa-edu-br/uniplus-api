namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Tira a pessoa da portaria. Quem consta em designação dela fica com a marca de retirada; os demais são apagados, com o
/// termo se ninguém mais o usa e com o contato se era a última portaria da pessoa no processo.
/// </summary>
public sealed class RetiradaDaPessoa(
    IAtuacoesDaPessoaNasBancas atuacoes,
    IPortariaDeDesignacaoRepository portarias,
    ITermoAssinadoDaBancaRepository termos,
    IContatoDaPessoaNoProcessoRepository contatos,
    AutoriaDoAto autoria)
{
    internal async Task<IEnumerable<object>> AplicarAsync(
        PortariaDeDesignacao portaria, PessoaDaPortaria pessoa, CancellationToken cancellationToken)
    {
        if (await atuacoes.ConstaEmDesignacaoDaPortariaAsync(portaria.Id, pessoa.Pessoa, cancellationToken).ConfigureAwait(false))
        {
            // A trava impede que uma alteração do contato grave depois da retirada.
            await contatos.TravarAsync(portaria.ProcessoSeletivoId, pessoa.Pessoa, cancellationToken).ConfigureAwait(false);
            _ = portaria.Retirar(pessoa.Id, autoria.Autora(), autoria.Agora());
            return [];
        }

        _ = portaria.Remover(pessoa.Id);
        portarias.Excluir(pessoa);
        return await ApagarOQueSobraAsync(portaria, pessoa, cancellationToken).ConfigureAwait(false);
    }

    // O termo e o contato são travados antes de se conferir quem os usa: outra portaria pode estar incluindo a pessoa agora.
    private async Task<IEnumerable<object>> ApagarOQueSobraAsync(
        PortariaDeDesignacao portaria, PessoaDaPortaria retirada, CancellationToken cancellationToken)
    {
        TermoAssinadoDaBanca? termo = retirada.TermoId is Guid id
            ? await termos.ObterParaMutacaoAsync(id, cancellationToken).ConfigureAwait(false)
            : null;
        await contatos.TravarAsync(portaria.ProcessoSeletivoId, retirada.Pessoa, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<PortariaDeDesignacao> daPessoa = await portarias
            .ListarDaPessoaAsync(portaria.ProcessoSeletivoId, retirada.Pessoa, cancellationToken).ConfigureAwait(false);
        PessoaDaPortaria[] demais = [.. daPessoa.SelectMany(p => p.Pessoas).Where(p => p.Id != retirada.Id)];
        if (demais.Length == 0)
        {
            await contatos.RemoverAsync(portaria.ProcessoSeletivoId, retirada.Pessoa, cancellationToken).ConfigureAwait(false);
        }

        return termo is null || demais.Any(p => p.TermoId == termo.Id) ? [] : Apagar(termo);
    }

    private IEnumerable<object> Apagar(TermoAssinadoDaBanca termo)
    {
        termos.Remover(termo);
        return termo.ChaveDefinitivaARemover is { } chave ? [new RemoverArquivosDosTermosDaBanca([chave])] : [];
    }
}
