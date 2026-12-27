namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>As bancas que a fase requer, como valores: a cópia do tipo e a regra de deliberação de cada uma, na posição declarada.</summary>
public sealed record BancasDaFase
{
    internal BancasDaFase(IReadOnlyList<BancaRequerida> bancas)
    {
        Declaradas = [.. BancaDeclarada.De([.. bancas.Select(static banca => (banca.Tipo, banca.RegraDeDeliberacao, banca.ConsequenciaDaAusencia))])
            .Select(banca => banca with
            {
                CandidatosAtendidos = [.. bancas[banca.Posicao].CandidatosAtendidos.Select(static categoria => categoria.Codigo)],
                Chave = bancas[banca.Posicao].Chave,
                Distribuicao = bancas[banca.Posicao].Distribuicao,
                Id = bancas[banca.Posicao].Id,
                CriterioDeAtribuicaoDoRecurso = bancas[banca.Posicao].Distribuicao.CriterioDeAtribuicaoDoRecurso,
                FormaDeAtribuicaoAosAvaliadores = bancas[banca.Posicao].Distribuicao.FormaDeAtribuicaoAosAvaliadores,
                ImpedeQuemAvaliouDeJulgarORecurso = bancas[banca.Posicao].ImpedeQuemAvaliouDeJulgarORecurso,
                PresidenciaPodeRedesignarRecurso = bancas[banca.Posicao].PresidenciaPodeRedesignarRecurso,
                BancaQueJulgaORecurso = bancas[banca.Posicao].BancaQueJulgaORecurso,
            })];

        IReadOnlySet<TipoDeBanca> recusados = CandidatosAtendidosPelasBancas.TiposRecusados(bancas);
        Grupos = [.. CandidatosAtendidosPelasBancas.Grupos(bancas).Where(grupo => !recusados.Contains(grupo.Tipo))];
    }

    public IReadOnlyList<BancaDeclarada> Declaradas { get; }

    /// <summary>As bancas da fase cuja cópia do tipo tem o papel de julgar o recurso em 2ª instância, na posição declarada.</summary>
    public IReadOnlyList<BancaDeclarada> BancasDaSegundaInstancia => [.. Declaradas.Where(static banca => banca.Tipo.JulgaASegundaInstancia)];

    /// <summary>
    /// Os grupos de bancas que atendem os mesmos candidatos, das posições em <see cref="Declaradas"/>. Os tipos cujos candidatos
    /// atendidos a fase recusa não têm grupo: não se sabe quem julga quem.
    /// </summary>
    internal IReadOnlyList<GrupoDeCandidatosAtendidos> Grupos { get; }
}
