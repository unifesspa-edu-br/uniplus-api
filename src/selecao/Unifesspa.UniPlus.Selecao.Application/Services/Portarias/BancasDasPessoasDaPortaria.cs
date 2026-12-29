namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As bancas em que cada pessoa está agora no processo: designação em montagem, vigente ou futura, em banca da configuração
/// vigente que não foi encerrada. A leitura é uma só para todas as pessoas.
/// </summary>
public sealed class BancasDasPessoasDaPortaria(
    IAtuacoesDaPessoaNasBancas atuacoes, ICadastroDaBancaRepository cadastros, TimeProvider relogio)
{
    internal async Task<ILookup<(string Emissor, string ContaId), BancaDaPessoaDto>> ListarAsync(
        Guid processoId, IReadOnlyCollection<PessoaDaBanca> pessoas, IReadOnlyList<AnaliseDoProcesso> analises,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DesignacaoAtualDaPessoa> designacoes = await atuacoes
            .ListarDesignacoesAtuaisAsync(processoId, pessoas, [.. analises.SelectMany(a => a.Bancas).Distinct()], relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        (DesignacaoAtualDaPessoa Designacao, AnaliseDoProcesso Analise)[] naConfiguracao = [.. NaConfiguracao(designacoes, analises)];
        IReadOnlyDictionary<Guid, CadastroNaRevisao> lidos = await cadastros
            .ListarParaLeituraAsync(processoId, [.. naConfiguracao.Select(par => par.Designacao.BancaId).Distinct()], cancellationToken)
            .ConfigureAwait(false);

        return naConfiguracao
            .Where(par => lidos.GetValueOrDefault(par.Designacao.BancaId)?.Cadastro.EstaEncerrada() != true)
            .ToLookup(
                par => (par.Designacao.Emissor, par.Designacao.ContaId),
                par => Projetar(par.Designacao, par.Analise, lidos.GetValueOrDefault(par.Designacao.BancaId)));
    }

    private static IEnumerable<(DesignacaoAtualDaPessoa, AnaliseDoProcesso)> NaConfiguracao(
        IEnumerable<DesignacaoAtualDaPessoa> designacoes, IReadOnlyList<AnaliseDoProcesso> analises)
    {
        foreach (DesignacaoAtualDaPessoa designacao in designacoes)
        {
            if (analises.FirstOrDefault(analise => analise.TemABanca(designacao.BancaId)) is { } analise)
            {
                yield return (designacao, analise);
            }
        }
    }

    private static BancaDaPessoaDto Projetar(DesignacaoAtualDaPessoa designacao, AnaliseDoProcesso analise, CadastroNaRevisao? lido) =>
        new(
            designacao.BancaId,
            lido?.Cadastro.Nome ?? NomeSemCadastro(analise, designacao.BancaId),
            designacao.PortariaId,
            analise.AnaliseId,
            analise.FaseId,
            analise.EtapaId,
            CodigoComRotulo<EstadoDaDesignacaoNaBanca>.De(
                designacao.EmMontagem ? EstadoDaDesignacaoNaBanca.EmMontagem : EstadoDaDesignacaoNaBanca.Designada),
            CodigoComRotulo<TitularidadeNaBanca>.De(designacao.Titularidade),
            CodigoComRotulo<FuncaoNaBanca>.De(designacao.Funcao),
            ProjecaoDoCadastroDasBancas.PeriodosDeTrabalho(lido));

    // Análise com mais de uma banca sem nome: o número diz qual é.
    private static string NomeSemCadastro(AnaliseDoProcesso analise, Guid bancaId) =>
        analise.Bancas.Count == 1 ? analise.Nome : $"{analise.Nome} — banca {analise.Bancas.TakeWhile(id => id != bancaId).Count() + 1}";
}
