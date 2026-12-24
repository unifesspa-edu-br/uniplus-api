namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Resolve os dados que uma regra cita sobre a inscrição enviada, na versão do formulário e com as opções de curso do contexto recebido: a
/// mesma avaliação do formulário do envio, com as respostas gravadas e as páginas dadas como concluídas, sem regra de comprovação, sem
/// arquivo e sem consulta externa. Em geral são a versão que a inscrição fixou e as opções dela (UNI-REQ-0084); na análise da banca, a
/// versão que a chamada segue e só a oferta de curso da convocação. Com duas opções, o formulário é avaliado uma vez sobre a união das
/// ofertas, como a exigência de documento o lê.
/// </summary>
internal sealed class DadosCitadosNaVersaoFixada
{
    internal const string NascimentoDoCandidato = "DATA_NASCIMENTO";

    private readonly ContextoDaVersaoFixada _contexto;
    private readonly IReadOnlyCollection<string> _citados;
    private readonly DependenciasDaAvaliacao _dependencias;
    private readonly IReadOnlySet<string> _derivados;
    private readonly Dictionary<string, IReadOnlySet<string>> _subitens;
    private readonly bool _precisaDoNascimentoDoCandidato;

    internal DadosCitadosNaVersaoFixada(ContextoDaVersaoFixada contexto, DependenciasDaInscricao.CitacoesDosGatilhos citacoes)
    {
        _citados = citacoes.DoCandidato;
        _dependencias = AvaliacaoDaInscricao.DependenciasDosDadosCitados(contexto.Configuracao, citacoes);
        _derivados = AvaliacaoDaInscricao.DerivadosDoSistemaAlcancados(
            contexto.Configuracao, DependenciasDaInscricao.AlvosDoFechamento(contexto.Configuracao.Definicao, citacoes));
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

    /// <summary>Se algum dado alcançado se calcula de uma data de referência, que vem das versões divulgadas.</summary>
    internal bool CalculaDadoDeData => _derivados.Overlaps(DerivadosDoSistema.DadosQueDependemDeData);

    /// <summary>
    /// Os campos de que os dados citados dependem, os derivados do sistema que eles alcançam e, de cada grupo, os subitens
    /// de que dependem com os que decidem se eles aparecem na ocorrência: só eles são lidos. No grupo que inclui o
    /// candidato, a idade de quem é ele vem da data de nascimento dele, e o parentesco diz qual ocorrência é a dele.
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
            .Select(dado => dado[(grupo.Length + 1)..]).SelectMany(ComOQueSeLe));
        if (definicao?.IncluiCandidato == true) pendentes.Enqueue(CandidatoComoMembro.DadoParentesco);
        HashSet<string> pedidos = new(StringComparer.Ordinal);
        while (pendentes.TryDequeue(out string? subitem))
        {
            if (!pedidos.Add(subitem)) continue;
            foreach (string citado in subitens.Where(s => s.DadoCodigo == subitem).SelectMany(static s => s.DadosCitados).SelectMany(ComOQueSeLe)) pendentes.Enqueue(citado);
        }
        return pedidos;
    }

    // A idade e a maioridade gravadas no envio prevalecem sobre o recálculo, cuja data de referência muda com a versão.
    private static IEnumerable<string> ComOQueSeLe(string dado) =>
        IdadeDoMembro.EhCalculado(dado) ? DerivadosDoSistema.DependenciasDoMembro(dado).Prepend(dado) : DerivadosDoSistema.DependenciasDoMembro(dado);

    /// <param name="datas">As datas de referência das versões divulgadas que introduziram cada dado para a inscrição.</param>
    /// <param name="informados">
    /// Os dados que não vêm da inscrição, como a modalidade em que a pessoa foi convocada; o que o próprio formulário coleta
    /// ou deriva continua valendo pelo formulário.
    /// </param>
    /// <returns>
    /// Uma entrada para cada dado citado da pessoa candidata: o que a versão fixada não tem fica indeterminado, porque ela nunca o viu.
    /// </returns>
    internal DadosResolvidosDaInscricao Resolver(RespostasLidas lida, EnvioDasRespostas? envio, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas,
        IReadOnlyDictionary<string, DadoResolvido> informados)
    {
        IReadOnlyDictionary<string, DadoResolvido> derivados = DerivadosDoSistemaInscricao.DaInscricaoEnviada(lida.Formulario, datas, _derivados);
        AvaliacaoFormulario formulario = AvaliacaoDaInscricaoPorOpcao.AvaliarFormulario(_contexto, Entrada(lida.Formulario, Juntar(derivados, informados), envio));
        return new(_citados.Distinct(StringComparer.Ordinal)
                .ToDictionary(static dado => dado, dado => formulario.Dados.GetValueOrDefault(dado) ?? DadoResolvido.Indeterminado(), StringComparer.Ordinal),
            DerivadosDoSistemaInscricao.CalculadosSemGravacao(lida, datas, derivados))
        {
            FormularioAvaliado = formulario,
        };
    }

    private static Dictionary<string, DadoResolvido> Juntar(
        IReadOnlyDictionary<string, DadoResolvido> derivados, IReadOnlyDictionary<string, DadoResolvido> informados)
    {
        Dictionary<string, DadoResolvido> juntos = new(derivados, StringComparer.Ordinal);
        foreach ((string dado, DadoResolvido informado) in informados) juntos[dado] = informado;
        return juntos;
    }

    private EntradaDaAvaliacaoDaInscricao Entrada(FormularioDaInscricao gravado, IReadOnlyDictionary<string, DadoResolvido> conhecidos, EnvioDasRespostas? envio) =>
        EntradaDaAvaliacaoDaInscricao.Montar(DerivadosDoSistemaInscricao.ComOsDerivados(_contexto.Admitidas.Definicoes), new(
            gravado.Preenchimento.Respostas,
            CalculosGravadosDaFamilia.Incorporar(InscricaoRequestMapper.ParaAvaliacao(gravado.Preenchimento.Grupos), gravado.Preenchimento),
            conhecidos, AvaliacaoDaInscricao.CodigosDasPaginasAvaliadas(_contexto.Configuracao), envio, EntradaDaAvaliacaoDaInscricao.SemApresentacoes));
}
