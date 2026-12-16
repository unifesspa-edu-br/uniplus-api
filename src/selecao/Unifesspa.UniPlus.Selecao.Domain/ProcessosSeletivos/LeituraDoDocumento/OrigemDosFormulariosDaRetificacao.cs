namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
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
        return new OrigemNoDocumento(listas, []);
    }
}
