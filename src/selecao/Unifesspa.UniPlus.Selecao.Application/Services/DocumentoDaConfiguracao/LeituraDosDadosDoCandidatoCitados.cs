namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que o documento cita do catálogo de dados do candidato: o vocabulário do desempate e cada dado que a coleta cita.</summary>
/// <param name="DadosDoDesempate">O vocabulário que o desempate por condição pode citar; vazio quando o documento não cita essa regra.</param>
/// <param name="DadosDaColeta">Os dados que a coleta cita, pelo código; o dado que o catálogo não tem fica de fora.</param>
internal sealed record DadosDoCandidatoLidos(
    IReadOnlyDictionary<string, DescritorDadoCandidato> DadosDoDesempate,
    IReadOnlyDictionary<string, DadoDoCandidatoCitado> DadosDaColeta,
    IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> DadosParaOpcoes);

/// <summary>
/// Lê o catálogo de dados do candidato uma só vez por documento, quando a coleta ou o desempate por condição citam algum dado, e dessa
/// leitura tira o vocabulário do desempate e a cópia de cada dado que a coleta cita. Sem citação, o catálogo não é consultado.
/// </summary>
public sealed class LeituraDosDadosDoCandidatoCitados(IDadoCandidatoReader dadosDoCandidato)
{
    internal async Task<DadosDoCandidatoLidos> LerAsync(CodigosCitadosPorCadastro codigos, CancellationToken cancellationToken)
    {
        bool desempateCita = codigos.Regras.Any(static regra => regra.Codigo == RegraDeDesempate.CondicaoSobreDado.Codigo());
        if (!desempateCita && codigos.DadosDoCandidato.Count == 0)
        {
            return new(new Dictionary<string, DescritorDadoCandidato>(), new Dictionary<string, DadoDoCandidatoCitado>(), new Dictionary<string, DadoDoCatalogoParaOpcoes>());
        }

        DadosDoDesempate dados = await DadosDoDesempate.LerAsync(dadosDoCandidato, cancellationToken).ConfigureAwait(false);

        return new(
            desempateCita ? dados.Vocabulario : new Dictionary<string, DescritorDadoCandidato>(),
            DaColeta(codigos.DadosDoCandidato, dados.Catalogo), CatalogoDosDadosCitadosDoVivo.ParaOpcoes([.. dados.Catalogo.Values]));
    }

    private static Dictionary<string, DadoDoCandidatoCitado> DaColeta(
        IReadOnlyList<string> codigos, IReadOnlyDictionary<string, DadoCandidatoView> catalogo) =>
        codigos
            .Distinct(StringComparer.Ordinal)
            .Where(catalogo.ContainsKey)
            .ToDictionary(static codigo => codigo, codigo => Citado(catalogo[codigo]), StringComparer.Ordinal);

    internal static DadoDoCandidatoCitado Citado(DadoCandidatoView dado) =>
        new(VocabularioDeDados.ParaRegras(dado), VocabularioDeDados.CopiaNoCatalogo(dado));
}
