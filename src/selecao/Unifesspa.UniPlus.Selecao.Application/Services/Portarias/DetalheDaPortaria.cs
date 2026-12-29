namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Monta o detalhe da portaria, lendo de uma vez os contatos, os termos e as bancas das pessoas.</summary>
public sealed class DetalheDaPortaria(
    IPortariaDeDesignacaoRepository portarias,
    IContatoDaPessoaNoProcessoRepository contatos,
    ITermoAssinadoDaBancaRepository termos,
    BancasDasPessoasDaPortaria bancas)
{
    internal async Task<PortariaDto> MontarAsync(
        PortariaAberta aberta, IReadOnlyList<PessoaDaPortaria> visiveis, CancellationToken cancellationToken)
    {
        PortariaDeDesignacao portaria = aberta.Portaria;
        ILookup<Guid, UsoDaPortaria> usos = await portarias.ListarUsosAsync([portaria.Id], cancellationToken).ConfigureAwait(false);
        PessoaDaPortariaDto[] pessoas = await PessoasAsync(aberta, visiveis, cancellationToken).ConfigureAwait(false);

        return new(
            portaria.Id,
            portaria.Numero,
            portaria.Data,
            [.. aberta.Acesso.Informadas(portaria.Analises.Select(a => a.AnaliseId))
                .Select(a => new AnaliseDaPortariaDto(a.AnaliseId, a.FaseId, a.EtapaId, a.Nome))],
            !usos[portaria.Id].Any(uso => uso.Registrada),
            pessoas);
    }

    private async Task<PessoaDaPortariaDto[]> PessoasAsync(
        PortariaAberta aberta, IReadOnlyList<PessoaDaPortaria> visiveis, CancellationToken cancellationToken)
    {
        DadosDasPessoas dados = await LerAsync(aberta, visiveis, cancellationToken).ConfigureAwait(false);

        return [.. visiveis
            .OrderBy(p => p.Pessoa.Nome, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => Projetar(
                p,
                dados.Contatos.FirstOrDefault(c => c.Emissor == p.Pessoa.Emissor && c.ContaId == p.Pessoa.ContaId),
                dados.Termos.FirstOrDefault(t => t.Id == p.TermoId),
                [.. dados.Bancas[(p.Pessoa.Emissor, p.Pessoa.ContaId)]]))];
    }

    private async Task<DadosDasPessoas> LerAsync(
        PortariaAberta aberta, IReadOnlyList<PessoaDaPortaria> visiveis, CancellationToken cancellationToken)
    {
        Guid processoId = aberta.Portaria.ProcessoSeletivoId;
        PessoaDaBanca[] contas = [.. visiveis.Select(p => p.Pessoa)];

        return new(
            await contatos.ListarAsync(processoId, contas, cancellationToken).ConfigureAwait(false),
            await termos.ListarAsync([.. visiveis.Where(p => p.TermoId is not null).Select(p => p.TermoId!.Value)], cancellationToken)
                .ConfigureAwait(false),
            await bancas.ListarAsync(processoId, contas, aberta.Acesso.Informadas(aberta.Acesso.Permitidas), cancellationToken).ConfigureAwait(false));
    }

    private static PessoaDaPortariaDto Projetar(
        PessoaDaPortaria pessoa, ContatoDaPessoaNoProcesso? contato, TermoAssinadoDaBanca? termo,
        IReadOnlyList<BancaDaPessoaDto> bancasDaPessoa) =>
        new(
            pessoa.Id,
            pessoa.Pessoa.Nome ?? string.Empty,
            contato?.Telefone.Valor,
            contato?.Email.Valor,
            SituacaoDoTermoNaTela.De(termo),
            termo?.MotivoDaRecusa is { } motivo ? CodigoComRotulo<MotivoDeRecusaDoArquivo>.De(motivo) : null,
            !pessoa.Retirada && termo?.Situacao == SituacaoDoArquivoDoCandidato.Verificado,
            pessoa.RetiradaEm,
            bancasDaPessoa);

    private sealed record DadosDasPessoas(
        IReadOnlyList<ContatoDaPessoaNoProcesso> Contatos,
        IReadOnlyList<TermoAssinadoDaBanca> Termos,
        ILookup<(string, string), BancaDaPessoaDto> Bancas);
}
