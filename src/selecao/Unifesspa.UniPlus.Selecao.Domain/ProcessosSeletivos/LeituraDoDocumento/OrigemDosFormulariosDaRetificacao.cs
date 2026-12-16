namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Posições dos formulários finais no documento da retificação.</summary>
public static class OrigemDosFormulariosDaRetificacao
{
    internal static OrigemNoDocumento Das(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracaoFinal)
    {
        var posicoes = declaracoes.Formularios.Where(static f => f.Codigo is not null)
            .GroupBy(static f => f.Codigo!, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, static g => g.First().PosicaoNoDocumento, StringComparer.Ordinal);
        FormularioProcesso[] formularios = OrdemDaConfiguracao.Formularios(configuracaoFinal.Coleta.Formularios).ToArray();
        if (formularios.Any(f => !posicoes.ContainsKey(f.Codigo.Valor))) return OrigemNoDocumento.Identidade;
        Dictionary<string, IReadOnlyList<int>> listas = new(StringComparer.Ordinal)
        {
            [PartesRecusadasDaColeta.ListaDosFormularios] = [.. formularios.Select(f => posicoes[f.Codigo.Valor])],
        };
        AcrescentarTermos(listas, formularios, declaracoes, configuracaoFinal);
        return new OrigemNoDocumento(listas, []);
    }

    private static void AcrescentarTermos(Dictionary<string, IReadOnlyList<int>> listas, FormularioProcesso[] formularios,
        DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao)
    {
        for (int i = 0; i < formularios.Length; i++)
        {
            FormularioProcesso formulario = formularios[i];
            FormularioNoDocumento enviado = declaracoes.Formularios.First(f => f.Codigo == formulario.Codigo.Valor);
            listas[$"formularios[{i}].termos"] = [.. OrdemDaConfiguracao.TermosDoFormulario(configuracao.Coleta.TermosDo(formulario))
                .Select(termo => enviado.Termos.FirstOrDefault(t => t.Codigo == termo.Codigo)?.PosicaoNoDocumento ?? OrigemNoDocumento.SemOrigem)];
        }
    }

}
