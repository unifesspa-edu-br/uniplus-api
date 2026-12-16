namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ProcessosSeletivos.Dados;
using Domain.ProcessosSeletivos.Opcoes;
using Domain.ValueObjects;

using Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// A visão do catálogo de dados vivo que as conferências das regras de formulário e de exigência usam, montada da mesma
/// leitura do catálogo que as demais conferências da operação: a fase em que cada dado fica conhecido, os dados declarados, os
/// de integração e as dependências dos derivados que o catálogo registra, que são os agregados sobre grupo repetível e os
/// derivados do sistema. As regras de derivação do processo entram depois, no conhecimento dos dados.
/// </summary>
internal static class CatalogoDosDadosCitadosDoVivo
{
    internal static CatalogoDosDadosCitados De(IEnumerable<DadoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        DadoCandidatoView[] dados = [.. catalogo];

        return new(VocabularioDeDados.PontoResolucaoPorDado(dados), CodigosDeOrigem(dados, OrigemDado.Declarado), DependenciasDosDerivados(dados))
        {
            DadosDeIntegracao = CodigosDeOrigem(dados, OrigemDado.Integracao),
            DadosQueExigemCalculo = [.. dados.Where(static dado => VinculoDeDado.Usa(dado.Binding, MecanismoDoVinculo.RegraDeDerivacao)
                || VinculoDeDado.Usa(dado.Binding, MecanismoDoVinculo.AtributoCandidato)).Select(static dado => dado.Codigo)],
            DadosCalculados = CodigosDeOrigem(dados, OrigemDado.Calculado),
        };
    }

    internal static IReadOnlyDictionary<string, DadoDoCandidatoCitado> DadosDoCandidato(IEnumerable<DadoCandidatoView> dados) =>
        dados.ToDictionary(static dado => dado.Codigo, LeituraDosDadosDoCandidatoCitados.Citado, StringComparer.Ordinal);

    internal static IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> ParaOpcoes(IReadOnlyList<DadoCandidatoView> dados)
    {
        IReadOnlyDictionary<string, string> membros = VocabularioDeDados.MembroPorAgregado(dados);
        return dados.ToDictionary(static dado => dado.Codigo, dado => new DadoDoCatalogoParaOpcoes(
            VocabularioDeDados.OpcoesDoProcesso(dado) && !VinculoDeDado.Usa(dado.Binding, MecanismoDoVinculo.ResumoDeGrupo),
            dado.CardinalidadeValor == QuantidadeDeValores.VariosValores,
            [.. membros.Where(par => string.Equals(par.Value, dado.Codigo, StringComparison.Ordinal)).Select(static par => par.Key)], dado.Nome), StringComparer.Ordinal);
    }

    private static string[] CodigosDeOrigem(DadoCandidatoView[] dados, OrigemDado origem) =>
        [.. dados.Where(dado => dado.OrigemValor == origem).Select(static dado => dado.Codigo)];

    private static Dictionary<string, IReadOnlyCollection<string>> DependenciasDosDerivados(DadoCandidatoView[] dados)
    {
        HashSet<string> codigos = [.. dados.Select(static dado => dado.Codigo)];
        Dictionary<string, IReadOnlyCollection<string>> dependencias = new(StringComparer.Ordinal);

        foreach ((string agregado, string membro) in VocabularioDeDados.MembroPorAgregado(dados))
        {
            dependencias[agregado] = [membro];
        }

        foreach ((string derivado, IReadOnlyList<string> doSistema) in DerivadosDoSistema.Dependencias.Where(par => codigos.Contains(par.Key)))
        {
            dependencias.TryAdd(derivado, doSistema);
        }

        return dependencias;
    }
}
