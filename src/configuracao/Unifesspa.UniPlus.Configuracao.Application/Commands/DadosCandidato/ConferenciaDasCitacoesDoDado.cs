namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O que a definição nova de um dado deixaria de valer nas coisas que o citam, dentro da
/// Configuração (ADR-0136): as regras padrão de outros derivados, os agregados que o apontam como
/// membro, os modelos de formulário e as regras de aplicabilidade das modalidades. Cada citação é
/// conferida contra o catálogo com o dado alterado e contra o catálogo atual: só a recusa que a
/// alteração causa conta, e a citação que já estava fora (dado desativado que o modelo já vinculava,
/// por exemplo) continua como estava. Uma recusa por citação, que lista o que deixaria de valer.
/// </summary>
internal static class ConferenciaDasCitacoesDoDado
{
    public static List<FieldError> Conferir(
        string codigo,
        CatalogoDeDados antes,
        CatalogoDeDados depois,
        IReadOnlyList<ModeloFormulario> modelos,
        IReadOnlyList<Modalidade> modalidades)
    {
        List<FieldError> erros = [];
        ConferirAgregados(erros, codigo, antes, depois);
        ConferirRegrasPadrao(erros, codigo, antes, depois);
        ConferirModelos(erros, codigo, antes, depois, modelos);
        ConferirModalidades(erros, codigo, antes, depois, modalidades);
        return erros;
    }

    private static void ConferirAgregados(List<FieldError> erros, string codigo, CatalogoDeDados antes, CatalogoDeDados depois)
    {
        DadoCandidato alterado = depois.Dados.First(f => string.Equals(f.Codigo, codigo, StringComparison.Ordinal));
        DadoCandidato membroAntes = antes.Dados.First(f => string.Equals(f.Codigo, codigo, StringComparison.Ordinal));

        foreach (DadoCandidato agregado in depois.Dados.Where(f => !string.Equals(f.Codigo, codigo, StringComparison.Ordinal) && f.DadoDeMembroAgregado == codigo))
        {
            string[] novos = Novas(
                agregado.MotivosPelosQuaisDeixaDeAgregar(alterado, depois),
                agregado.MotivosPelosQuaisDeixaDeAgregar(membroAntes, antes));
            Recusar(erros, "agregados", agregado.Codigo, DadoCandidatoErrorCodes.AlteracaoQuebraAgregadoDoDado,
                $"O agregado '{agregado.Codigo}' deixaria de valer", novos);
        }
    }

    private static void ConferirRegrasPadrao(List<FieldError> erros, string codigo, CatalogoDeDados antes, CatalogoDeDados depois)
    {
        foreach (DadoCandidato outro in depois.Dados.Where(f => !string.Equals(f.Codigo, codigo, StringComparison.Ordinal)
            && f.RegrasPadrao.Any(r => r.DadosCitados.Contains(codigo, StringComparer.Ordinal))))
        {
            string[] novas = Novas(
                ValidadorRegrasPadrao.Validar(outro, RegraPadraoLida.DasGravadas(outro.RegrasPadrao), depois).Errors,
                ValidadorRegrasPadrao.Validar(outro, RegraPadraoLida.DasGravadas(outro.RegrasPadrao), antes).Errors);
            Recusar(erros, "regrasPadrao", outro.Codigo, DadoCandidatoErrorCodes.AlteracaoQuebraRegraPadraoDeOutroDado,
                $"As regras padrão de '{outro.Codigo}' deixariam de valer", novas);
        }
    }

    private static void ConferirModelos(List<FieldError> erros, string codigo, CatalogoDeDados antes, CatalogoDeDados depois, IReadOnlyList<ModeloFormulario> modelos)
    {
        foreach (ModeloFormulario modelo in modelos.Where(m => ConferenciaDoModelo.Vinculos(m.Conteudo).Dados.Contains(codigo)))
        {
            string[] novas = Novas(ErrosDoModelo(modelo, depois), ErrosDoModelo(modelo, antes));
            Recusar(erros, "modelos", modelo.Codigo, DadoCandidatoErrorCodes.AlteracaoQuebraModeloDeFormulario,
                $"O modelo de formulário '{modelo.Codigo}' deixaria de valer", novas);
        }
    }

    private static void ConferirModalidades(List<FieldError> erros, string codigo, CatalogoDeDados antes, CatalogoDeDados depois, IReadOnlyList<Modalidade> modalidades)
    {
        foreach (Modalidade modalidade in modalidades.Where(m => m.RegraDeAplicabilidade.DadosCitados.Contains(codigo, StringComparer.Ordinal)))
        {
            string[] novas = Novas(
                ConferenciaDaRegraDeAplicabilidade.Conferir(modalidade.RegraDeAplicabilidade, modalidade.RegraDeAplicabilidade, depois),
                ConferenciaDaRegraDeAplicabilidade.Conferir(modalidade.RegraDeAplicabilidade, modalidade.RegraDeAplicabilidade, antes));
            Recusar(erros, "modalidades", modalidade.Codigo.Valor, DadoCandidatoErrorCodes.AlteracaoQuebraRegraDeAplicabilidade,
                $"A regra de aplicabilidade da modalidade '{modalidade.Codigo.Valor}' deixaria de valer", novas);
        }
    }

    /// <summary>O conteúdo gravado do modelo contra o catálogo, com o que ele já vincula tolerado.</summary>
    private static List<FieldError> ErrosDoModelo(ModeloFormulario modelo, CatalogoDeDados dados)
    {
        CatalogoDoModelo catalogo = CatalogoDoModelo.De([.. dados.Dados]);
        LeituraDoConteudo leitura = new(catalogo.Formatos);
        ConteudoLido lido = leitura.Ler(modelo.ToView().Conteudo);
        return [.. leitura.Recusas, .. ConferenciaDoModelo.Conferir(lido, catalogo, new Dictionary<Guid, Contracts.VersaoTermoConsentimentoView>(), ConferenciaDoModelo.VinculosGravados(modelo.Conteudo))];
    }

    private static string[] Novas(IEnumerable<FieldError> depois, IEnumerable<FieldError> antes) =>
        [.. DiferencaDeRecusas.Novas(depois, antes).Select(static e => e.Error.Message).Distinct(StringComparer.Ordinal)];

    private static void Recusar(List<FieldError> erros, string citacao, string citante, string codigoErro, string inicio, string[] motivos)
    {
        if (motivos.Length > 0)
        {
            erros.Add(new($"citacoes.{citacao}.{citante}", new DomainError(codigoErro, $"{inicio}: {string.Join(" ", motivos)}")));
        }
    }
}
