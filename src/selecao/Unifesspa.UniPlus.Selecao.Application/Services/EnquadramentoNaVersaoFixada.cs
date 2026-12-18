namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O enquadramento de cada condição da regra para uma inscrição, por alternativa e condição, e os dados calculados que ela ainda não gravou.</summary>
internal sealed record EnquadramentoDaInscricao(IReadOnlyList<IReadOnlyList<Ternario>> PorCondicao, IReadOnlyList<DadoCalculadoAGravar> CalculadosAGravar)
{
    /// <summary>A regra sem enquadramento: toda condição se aplica a toda inscrição.</summary>
    internal static EnquadramentoDaInscricao TodasSeAplicam(RegraDeHomologacaoDasInscricoes regra) =>
        new(EnquadramentoNaVersaoFixada.PorCondicao(regra, static _ => Ternario.Verdadeiro), []);
}

/// <summary>
/// Avalia o enquadramento das condições da regra de homologação sobre a inscrição enviada, na versão do formulário que ela
/// fixou e com as opções de curso dela (UNI-REQ-0265): a mesma avaliação do formulário do envio, com as respostas gravadas e as
/// páginas da inscrição dadas como concluídas, sem regra de comprovação, sem arquivo e sem consulta externa. Com duas opções,
/// o formulário é avaliado uma vez sobre a união das ofertas, como a exigência de documento o lê.
/// </summary>
internal sealed class EnquadramentoNaVersaoFixada
{
    private const string NascimentoDoCandidato = "DATA_NASCIMENTO";

    private readonly ContextoDaVersaoFixada _contexto;
    private readonly RegraDeHomologacaoDasInscricoes _regra;
    private readonly DependenciasDaAvaliacao _dependencias;
    private readonly IReadOnlySet<string> _derivados;
    private readonly Dictionary<string, IReadOnlySet<string>> _subitens;
    private readonly bool _precisaDoNascimentoDoCandidato;

    internal EnquadramentoNaVersaoFixada(ContextoDaVersaoFixada contexto, RegraDeHomologacaoDasInscricoes regra)
    {
        _regra = regra;
        string[] citados = DadosCitados(regra);
        _dependencias = AvaliacaoDaInscricao.DependenciasDosDadosCitados(contexto.Configuracao, citados);
        _derivados = AvaliacaoDaInscricao.DerivadosDoSistemaAlcancados(contexto.Configuracao, citados);
        _subitens = _dependencias.Grupos.ToDictionary(grupo => grupo, grupo => (IReadOnlySet<string>)SubitensPedidos(contexto.Configuracao.Definicao, grupo), StringComparer.Ordinal);
        _precisaDoNascimentoDoCandidato = contexto.Configuracao.Definicao.Paginas.SelectMany(static pagina => pagina.Grupos)
            .Any(grupo => grupo.IncluiCandidato && _subitens.TryGetValue(grupo.Codigo, out IReadOnlySet<string>? pedidos) && pedidos.Contains(IdadeDoMembro.Nascimento));
        _contexto = contexto with
        {
            Configuracao = contexto.Configuracao with { Definicao = contexto.Configuracao.Definicao.ComOsSubitensDosGrupos(_subitens) },
            ConfiguracaoDaPrimeiraOpcao = contexto.ConfiguracaoDaPrimeiraOpcao with { Definicao = contexto.ConfiguracaoDaPrimeiraOpcao.Definicao.ComOsSubitensDosGrupos(_subitens) },
            ConfiguracaoDaSegundaOpcao = contexto.ConfiguracaoDaSegundaOpcao is { } segunda ? segunda with { Definicao = segunda.Definicao.ComOsSubitensDosGrupos(_subitens) } : null,
        };
    }

    internal static string[] DadosCitados(RegraDeHomologacaoDasInscricoes regra) =>
        [.. regra.Alternativas.SelectMany(static alternativa => alternativa.Condicoes)
            .SelectMany(static condicao => condicao.Enquadramento?.DadosCitados ?? []).Distinct(StringComparer.Ordinal)];

    internal static IReadOnlyList<IReadOnlyList<Ternario>> PorCondicao(RegraDeHomologacaoDasInscricoes regra, Func<CondicaoDeHomologacao, Ternario> avaliar) =>
        [.. regra.Alternativas.Select(alternativa => (IReadOnlyList<Ternario>)[.. alternativa.Condicoes.Select(avaliar)])];

    /// <summary>Se algum dado alcançado se calcula de uma data de referência, que vem das versões divulgadas.</summary>
    internal bool CalculaDadoDeData => _derivados.Overlaps(DerivadosDoSistema.DadosQueDependemDeData);

    /// <summary>
    /// Os campos de que o enquadramento depende, os derivados do sistema que ele alcança e, de cada grupo, os subitens que ele
    /// cita com os que decidem se eles aparecem na ocorrência: só eles são lidos. No grupo que inclui o candidato, a idade de
    /// quem é ele vem da data de nascimento dele, e o parentesco diz qual ocorrência é a dele.
    /// </summary>
    internal RespostasPedidas Pedidas
    {
        get
        {
            IEnumerable<string> doCandidato = _precisaDoNascimentoDoCandidato ? [NascimentoDoCandidato] : [];
            return new(new HashSet<string>(_dependencias.Dados.Where(static dado => !dado.Contains('.', StringComparison.Ordinal)).Concat(_derivados).Concat(doCandidato),
                StringComparer.Ordinal), _subitens);
        }
    }

    private HashSet<string> SubitensPedidos(DefinicaoFormulario formulario, string grupo)
    {
        DefinicaoGrupo? definicao = formulario.Paginas.SelectMany(static pagina => pagina.Grupos).FirstOrDefault(g => g.Codigo == grupo);
        IReadOnlyList<DefinicaoItem> subitens = definicao?.Subitens ?? [];
        Queue<string> pendentes = new(_dependencias.Dados.Where(dado => dado.StartsWith(grupo + ".", StringComparison.Ordinal))
            .Select(dado => dado[(grupo.Length + 1)..]).SelectMany(DerivadosDoSistema.DependenciasDoMembro));
        if (definicao?.IncluiCandidato == true) pendentes.Enqueue(CandidatoComoMembro.DadoParentesco);
        HashSet<string> pedidos = new(StringComparer.Ordinal);
        while (pendentes.TryDequeue(out string? subitem))
        {
            if (!pedidos.Add(subitem)) continue;
            foreach (string citado in subitens.Where(s => s.DadoCodigo == subitem).SelectMany(static s => s.DadosCitados).SelectMany(DerivadosDoSistema.DependenciasDoMembro)) pendentes.Enqueue(citado);
        }
        return pedidos;
    }

    /// <param name="datas">As datas de referência das versões divulgadas que introduziram cada dado para a inscrição.</param>
    internal EnquadramentoDaInscricao Avaliar(RespostasLidasParaOEnquadramento lida, EnvioDasRespostas? envio, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas)
    {
        IReadOnlyDictionary<string, DadoResolvido> conhecidos = DerivadosDoSistemaInscricao.DaInscricaoEnviada(lida.Formulario, datas, _derivados);
        IReadOnlyDictionary<string, DadoResolvido> dados = AvaliacaoDaInscricaoPorOpcao.AvaliarFormulario(_contexto, Entrada(lida.Formulario, conhecidos, envio)).Dados;
        return new(PorCondicao(_regra, condicao => condicao.Enquadramento?.Avaliar(dados) ?? Ternario.Verdadeiro),
            DerivadosDoSistemaInscricao.CalculadosSemGravacao(lida, datas, conhecidos));
    }

    private EntradaDaAvaliacaoDaInscricao Entrada(FormularioDaInscricao gravado, IReadOnlyDictionary<string, DadoResolvido> conhecidos, EnvioDasRespostas? envio) =>
        EntradaDaAvaliacaoDaInscricao.Montar(DerivadosDoSistemaInscricao.ComOsDerivados(_contexto.Admitidas.Definicoes), new(
            gravado.Preenchimento.Respostas,
            CalculosGravadosDaFamilia.Incorporar(InscricaoRequestMapper.ParaAvaliacao(gravado.Preenchimento.Grupos), gravado.Preenchimento),
            conhecidos, AvaliacaoDaInscricao.CodigosDasPaginasDaInscricao(_contexto.Configuracao), envio, EntradaDaAvaliacaoDaInscricao.SemApresentacoes));
}
