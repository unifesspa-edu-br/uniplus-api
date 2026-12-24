namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Decide, pela permissão de emitir o parecer e pela designação na banca, o que a pessoa vê das inscrições nestas consultas, registra o
/// acesso a cada inscrição mostrada e põe o nome nelas.
/// </summary>
internal sealed class ProjetorDosPareceres(ProjetorDeItens projetor, AcessoAsInscricoesExibidas acesso, IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope codecs, IInscricaoRepository inscricoes)
{
    private static PermissionRequirement Permissao => PermissaoSelecao.InscricoesEmitirParecerDeClassificacao.Requisito;

    private static IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)> ParesDasRespostas =>
        ProtecaoDeclaradaNoDto.Pares<InscricaoComParecerDto>()
            .Concat(ProtecaoDeclaradaNoDto.Pares<CursoDaInscricaoAvaliadaDto>())
            .Concat(ProtecaoDeclaradaNoDto.Pares<ParecerRelidoDto>())
            .Concat(ProtecaoDeclaradaNoDto.Pares<IdentificadorDaInscricaoAvaliadaDto>());

    /// <returns>A recusa, já registrada, quando a pessoa não pode ver as inscrições; então a consulta não mostra nada.</returns>
    internal async Task<Result<DecisoesDaProjecao>> DecidirAsync(Guid processoId, AtoAutorizadoDaBanca ato, CancellationToken ct)
    {
        Result<ResourceContext> recurso = ato.Recurso(processoId, Permissao.Sensibilidade);
        if (recurso.IsFailure) return Result<DecisoesDaProjecao>.Failure(AcessoAoProcesso.NaoEncontrado());
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(new PortaDosPareceres(), recurso.Value!, ParesDasRespostas, ct).ConfigureAwait(false);
        Result<DecisaoPermitida> consulta = await acesso.DecidirAsync(DaClasseMaisAlta(decisoes), Permissao, recurso.Value!, ct).ConfigureAwait(false);
        return consulta.IsSuccess ? Result<DecisoesDaProjecao>.Success(decisoes) : Result<DecisoesDaProjecao>.Failure(consulta.Error!);
    }

    internal Task RegistrarAsync(DecisoesDaProjecao decisoes, IReadOnlyList<LinhaDoParecer> linhas, CancellationToken ct) =>
        acesso.RegistrarAsync(DaClasseMaisAlta(decisoes) ?? throw new InvalidOperationException("A consulta dos pareceres não foi autorizada."),
            linhas.Select(static linha => linha.InscricaoId), ct);

    /// <summary>
    /// Põe o nome nas inscrições. O nome é gravado cifrado: quem chama registra o acesso antes, e o nome que não pode ser mostrado nem é
    /// lido.
    /// </summary>
    internal async Task<IReadOnlyList<InscricaoComParecerDto>> NomearAsync(
        Guid processoId, IReadOnlyList<InscricaoComParecerDto> itens, DecisoesDaProjecao decisoes, CancellationToken ct)
    {
        if (itens.Count == 0 || !await PodeMostrarONomeAsync(processoId, decisoes, ct).ConfigureAwait(false)) return itens;
        Dictionary<Guid, string?> nomes = (await inscricoes.ObterResumosAsync(
            processoId, [.. itens.Select(static item => item.InscricaoId)], new(Nome: true, Cpf: false), ct).ConfigureAwait(false))
            .ToDictionary(static resumo => resumo.Id, static resumo => resumo.Nome);
        return [.. itens.Select(item => item with { Nome = nomes.GetValueOrDefault(item.InscricaoId) })];
    }

    private async Task<bool> PodeMostrarONomeAsync(Guid processoId, DecisoesDaProjecao decisoes, CancellationToken ct) =>
        decisoes.PermitePropriedade<InscricaoComParecerDto>(nameof(InscricaoComParecerDto.Nome))
        && (await VersoesDoProcessoNaListagem.LerAsync(processoId, processos, codecs, ct).ConfigureAwait(false)).NomeEntraNosPares;

    // Uma permissão libera todas as classes: a decisão da mais alta é a que o registro do acesso leva.
    private static DecisaoPermitida? DaClasseMaisAlta(DecisoesDaProjecao decisoes) =>
        decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel);

    /// <summary>A permissão do parecer libera o número, o nome, o resultado calculado de cada curso e o texto do parecer.</summary>
    private sealed class PortaDosPareceres : IPortaDePermissaoPorPar
    {
        public PermissionRequirement? Requisito(NaturezaDoItem natureza, ClassificacaoDeProtecao classificacao) => (natureza, classificacao) switch
        {
            (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno or ClassificacaoDeProtecao.Identificador or ClassificacaoDeProtecao.Sensivel) => Permissao,
            _ => null,
        };
    }
}
