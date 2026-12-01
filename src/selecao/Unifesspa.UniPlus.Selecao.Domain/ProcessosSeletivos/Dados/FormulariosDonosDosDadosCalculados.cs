namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O formulário a que pertence cada dado calculado no envio, escolhido na publicação e congelado com a versão. O dado calculado
/// pertence ao formulário que, na fase em que o dado fica conhecido, coleta uma dependência dele, direta ou pela cadeia; havendo
/// mais de um, vale o de menor código, porque os formulários da inscrição são enviados juntos. Sem dependência coletada na fase,
/// vale o formulário da inscrição que produz o CPF, que a publicação sempre garante.
/// </summary>
public static class FormulariosDonosDosDadosCalculados
{
    public sealed record DonoDoDado(string Dado, string FormularioCodigo);

    public static IReadOnlyList<DonoDoDado> Resolver(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros)
    {
        ArgumentNullException.ThrowIfNull(cadastros);

        return Resolver(configuracao, ConhecimentoDosDados.Da(configuracao, cadastros));
    }

    public static IReadOnlyList<DonoDoDado> Resolver(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(conhecimento);

        return Resolver(configuracao, conhecimento, DadosCalculados(configuracao));
    }

    internal static IReadOnlyList<DonoDoDado> Resolver(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento, IEnumerable<string> dados)
    {
        Dictionary<string, string> donos = DonosDosDados(configuracao, conhecimento, dados);

        // A modalidade da segunda opção é a mesma derivação aplicada à segunda oferta: pertence ao formulário da primeira.
        if (donos.TryGetValue(ModalidadeDoCandidato.Dado, out string? daModalidade))
        {
            donos[ModalidadeDoCandidato.DadoSegundaOpcao] = daModalidade;
        }

        return [.. donos.OrderBy(static par => par.Key, StringComparer.Ordinal).Select(static par => new DonoDoDado(par.Key, par.Value))];
    }

    private static Dictionary<string, string> DonosDosDados(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento, IEnumerable<string> dados)
    {
        OrdemDoCronograma ordem = OrdemDoCronograma.Do(conhecimento.Cronograma);
        string? ultimoRecurso = FormularioDaInscricaoQueProduzOCpf(configuracao, conhecimento);

        return dados.Distinct(StringComparer.Ordinal)
            .Select(dado => (Dado: dado, Formulario: FormularioDono(configuracao, conhecimento, ordem, dado) ?? ultimoRecurso))
            .Where(static item => item.Formulario is not null)
            .ToDictionary(static item => item.Dado, static item => item.Formulario!, StringComparer.Ordinal);
    }

    private static IEnumerable<string> DadosCalculados(ConfiguracaoDeclarada configuracao) =>
        configuracao.DerivacoesEfetivas().Select(static regra => regra.CodigoDado)
            .Concat(DerivadosDoSistema.Dependencias.Keys)
            .Distinct(StringComparer.Ordinal);

    private static string? FormularioDono(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento, OrdemDoCronograma ordem, string dado)
    {
        FaseConhecida conhecida = FaseEmQueODadoFicaConhecido.Resolver(conhecimento, ordem, dado);
        if (conhecida.Recusa is not null)
        {
            return null;
        }

        HashSet<string> dependencias = DependenciasDiretasEIndiretas(conhecimento, dado);
        return conhecimento.Coletas
            .Where(coleta => configuracao.EhDaInscricao(coleta.Formulario))
            .Where(coleta => conhecida.Fase is null || coleta.Formulario.FaseId == conhecida.Fase.Id)
            .Where(coleta => dependencias.Any(coleta.Produz))
            .Select(static coleta => coleta.Formulario.Codigo.Valor)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static HashSet<string> DependenciasDiretasEIndiretas(IOrigensDoDado origens, string dado)
    {
        HashSet<string> vistas = new(StringComparer.Ordinal);
        Stack<string> pendentes = new([dado]);
        while (pendentes.TryPop(out string? pendente))
        {
            foreach (string dependencia in DependenciasDe(origens, pendente).Where(vistas.Add))
            {
                pendentes.Push(dependencia);
            }
        }

        return vistas;
    }

    private static IEnumerable<string> DependenciasDe(IOrigensDoDado origens, string dado) =>
        origens.Dependencias(dado).Concat(DerivadosDoSistema.Dependencias.GetValueOrDefault(dado) ?? []);

    private static string? FormularioDaInscricaoQueProduzOCpf(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento) =>
        conhecimento.Coletas
            .Where(coleta => configuracao.EhDaInscricao(coleta.Formulario) && coleta.Produz(ConjuntoBasicoDaInscricao.Cpf))
            .Select(static coleta => coleta.Formulario.Codigo.Valor)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();
}
