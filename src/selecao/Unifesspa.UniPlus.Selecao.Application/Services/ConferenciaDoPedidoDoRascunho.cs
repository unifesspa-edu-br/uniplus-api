namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;

using Kernel.Domain.ValueObjects;
using Kernel.Results;

using Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Confere os campos do pedido de rascunho contra o formulário e o endereço.</summary>
public sealed class ConferenciaDoPedidoDoRascunho(ConferenciaDoEnderecoDaInscricao conferenciaDoEndereco)
{
    /// <summary>
    /// As recusas por campo do rascunho: primeiro as do formulário avaliado e, só se não houver, as do endereço. O CEP
    /// existir no Geo e ser da cidade declarada vale já no rascunho; o Geo fora do ar adia a conferência para o envio, e o
    /// rascunho continua salvável.
    /// </summary>
    public async Task<IReadOnlyList<FieldError>> RecusasAsync(PedidoDoRascunho pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        IReadOnlyList<FieldError> doFormulario = RecusasDoFormulario(pedido);
        if (doFormulario.Count > 0)
        {
            return doFormulario;
        }

        ConferenciaDosEnderecos doEndereco = await conferenciaDoEndereco.ConferirAsync(pedido.Corpo.Respostas, pedido.Contexto.Admitidas, aoEnviar: false, cancellationToken)
            .ConfigureAwait(false);
        return doEndereco.Recusas;
    }

    /// <summary>
    /// A avaliação usa a mescla, como no envio e na consulta (ADR-0143). No rascunho a forma também usa a mescla;
    /// na correção, as respostas já gravadas foram conferidas antes e só as recebidas precisam dessa conferência.
    /// </summary>
    private static IReadOnlyList<FieldError> RecusasDoFormulario(PedidoDoRascunho pedido)
    {
        Result<ResultadoDaAvaliacaoDaInscricao> avaliacao = AvaliarFormulario(pedido);
        if (avaliacao.IsFailure) return avaliacao.Errors;
        AvaliacaoFormulario formulario = avaliacao.Value!.Formulario;
        PreenchimentoDoCandidato anterior = pedido.InscricaoDeAvaliacao.Formulario.Preenchimento;
        IReadOnlyDictionary<string, JsonElement> respostas = pedido.Correcoes is null ? anterior.RespostasAposMesclar(pedido.Corpo.Respostas) : pedido.Corpo.Respostas;
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = pedido.Correcoes is null ? anterior.GruposAposMesclar(pedido.Corpo.Grupos) : pedido.Corpo.Grupos;
        return [.. PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(
            PreenchimentoDoCandidato.RecusasDeForma(respostas, grupos, pedido.Contexto.Admitidas).Where(PreenchimentoDoCandidato.EhRecusaDeValor), formulario),
            .. RecusasEstruturais(AvaliacaoDaInscricao.DaInscricao(pedido.Contexto.Configuracao, formulario), pedido.Envio.Dia)];
    }

    internal static Result<ResultadoDaAvaliacaoDaInscricao> AvaliarFormulario(PedidoDoRascunho pedido)
    {
        EntradaDaAvaliacaoDaInscricao entrada = EntradaComRespostasDoPedido(pedido);
        if (CitaSegundaOpcao(pedido.Contexto.Configuracao))
            (entrada, _) = AvaliacaoDaInscricaoPorOpcao.ComAModalidadeDaSegundaOpcao(pedido.Contexto, entrada);
        return AvaliacaoDaInscricao.Avaliar(pedido.Contexto.Configuracao, entrada);
    }

    private static EntradaDaAvaliacaoDaInscricao EntradaComRespostasDoPedido(PedidoDoRascunho pedido) =>
        EntradaDaAvaliacaoDaInscricao.Montar(
            DerivadosDoSistemaInscricao.ComOsDerivados(pedido.Contexto.Admitidas.Definicoes), new EntradaDaAvaliacaoDaInscricao(
            pedido.InscricaoDeAvaliacao.Formulario.Preenchimento.RespostasAposMesclar(pedido.Corpo.Respostas),
            CalculosGravadosDaFamilia.Incorporar(InscricaoRequestMapper.ParaAvaliacao(pedido.InscricaoDeAvaliacao.Formulario.Preenchimento.GruposAposMesclar(pedido.Corpo.Grupos)), pedido.Inscricao.Formulario.Preenchimento),
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal),
            pedido.Envio,
            EntradaDaAvaliacaoDaInscricao.SemApresentacoes,
            NaFaseDaInscricao: true)
            { Referencias = pedido.Contexto.ReferenciasPorDado() });

    private static bool CitaSegundaOpcao(ConfiguracaoAvaliavel configuracao)
    {
        DefinicaoFormulario definicao = configuracao.Definicao;
        IEnumerable<string> citados = definicao.Paginas.SelectMany(static p =>
            (p.Exibicao?.DadosCitados ?? []).Concat(p.Itens.SelectMany(static i => i.DadosCitados))
                .Concat(p.Grupos.SelectMany(static g => g.DadosDoCandidatoCitados)));
        citados = citados.Concat(definicao.Termos.SelectMany(static t =>
            (t.Exibicao?.DadosCitados ?? []).Concat(t.Obrigatoriedade.DadosCitados)))
            .Concat(definicao.Derivacoes.SelectMany(static d => d.DependenciasDeclaradas));
        return citados.Contains(AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao, StringComparer.Ordinal)
            || configuracao.RegrasDeComprovacao.RegrasSemGrupo.Any(CitaSegundaOpcaoNaComprovacao);
    }

    private static bool CitaSegundaOpcaoNaComprovacao(RegraDeComprovacao regra) =>
        (regra.DocumentoExigido?.Condicoes.Any(static c => c.Dado == AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao) ?? false)
        || regra.Itens.Any(CitaSegundaOpcaoNaComprovacao);

    /// <summary>
    /// Só a resposta que viola uma restrição do formulário é recusada — a ausência de resposta a um item obrigatório não é,
    /// porque o rascunho não exige obrigatórios. Cobre os itens de nível superior e os de cada ocorrência de grupo repetível: o
    /// membro do grupo responde um item como qualquer outro, e uma restrição violada ali é tão inválida quanto no nível superior.
    /// </summary>
    private static IReadOnlyList<FieldError> RecusasEstruturais(AvaliacaoFormulario avaliacao, DateOnly diaDoEnvio) =>
    [
        .. avaliacao.Itens
            .Where(static item => item.RestricoesVioladas.Count > 0)
            .Select(item => RecusaDaResposta.De(item.DadoCodigo, item, diaDoEnvio)),
        .. avaliacao.Grupos
            .SelectMany(grupo => grupo.Ocorrencias.SelectMany(ocorrencia => ocorrencia.Itens
                .Where(static item => item.RestricoesVioladas.Count > 0)
                .Select(item => RecusaDaResposta.De($"{grupo.Codigo}.{ocorrencia.Id}.{item.DadoCodigo}", item, diaDoEnvio)))),
    ];
}
