namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Retiradas e alterações dos formulários declaradas no documento.</summary>
public sealed record FormulariosDaRetificacao(IReadOnlySet<string> Retirados, IReadOnlyDictionary<string, bool> Obrigatoriedades, IReadOnlyDictionary<string, bool?>? OpcoesDeEnvio = null)
{
    /// <summary>Compara os formulários pelo código.</summary>
    public static FormulariosDaRetificacao De(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        var enviados = declaracoes.Formularios.Where(static f => f.Codigo is not null)
            .GroupBy(static f => f.Codigo!, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, static g => g.First(), StringComparer.Ordinal);
        var retirados = configuracao.Coleta.Formularios.Where(f => !enviados.ContainsKey(f.Codigo.Valor))
            .Select(static f => f.Codigo.Valor).ToHashSet(StringComparer.Ordinal);
        var obrigatoriedades = configuracao.Coleta.Formularios
            .Where(f => enviados.TryGetValue(f.Codigo.Valor, out FormularioNoDocumento? enviado) && enviado.Obrigatorio is { } valor && valor != f.Obrigatorio)
            .ToDictionary(static f => f.Codigo.Valor, f => enviados[f.Codigo.Valor].Obrigatorio!.Value, StringComparer.Ordinal);
        var opcoes = configuracao.Coleta.Formularios
            .Where(f => enviados.TryGetValue(f.Codigo.Valor, out FormularioNoDocumento? enviado) && enviado.PermiteEnviarComOCadastroEmAnalise != f.PermiteEnviarComOCadastroEmAnalise)
            .ToDictionary(static f => f.Codigo.Valor, f => enviados[f.Codigo.Valor].PermiteEnviarComOCadastroEmAnalise, StringComparer.Ordinal);
        return new(retirados, obrigatoriedades, opcoes);
    }

    internal MudancaDaConfiguracao Mudanca(ConfiguracaoDeclarada declaracao, ColetaDeclarada? incluidos = null)
    {
        MudancaDaConfiguracao[] retiradas = [.. declaracao.Coleta.Formularios.Where(f => Retirados.Contains(f.Codigo.Valor))
            .Select(f => RegrasDosFormularios.MudancaDaRemocao(declaracao, f))];
        MudancaDaConfiguracao entrada = incluidos is null ? new() : MudancaDaConfiguracao.AdotandoAColeta(incluidos);
        return new()
        {
            Formularios = Troca.Reunindo([.. retiradas.Select(static m => m.Formularios), entrada.Formularios]),
            Campos = Troca.Reunindo([.. retiradas.Select(static m => m.Campos), entrada.Campos]),
            GruposColetados = Troca.Reunindo([.. retiradas.Select(static m => m.GruposColetados), entrada.GruposColetados]),
            TermosExigidos = Troca.Reunindo([.. retiradas.Select(static m => m.TermosExigidos), entrada.TermosExigidos]),
        };
    }

}
