namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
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
        PreenchimentoDoCandidato anterior = pedido.Inscricao.Formulario.Preenchimento;
        return RecusasDasRespostasDoRascunho.Conferir(
            anterior.RespostasAposMesclar(pedido.Corpo.Respostas), anterior.GruposAposMesclar(pedido.Corpo.Grupos),
            pedido.Contexto, avaliacao.Value!.Formulario, pedido.Envio.Dia);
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
            pedido.Inscricao.Formulario.Preenchimento.RespostasAposMesclar(pedido.Corpo.Respostas),
            CalculosGravadosDaFamilia.Incorporar(InscricaoRequestMapper.ParaAvaliacao(pedido.Inscricao.Formulario.Preenchimento.GruposAposMesclar(pedido.Corpo.Grupos)), pedido.Inscricao.Formulario.Preenchimento),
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
            || configuracao.RegrasAvaliadas.RegrasSemGrupo.Any(CitaSegundaOpcaoNaComprovacao);
    }

    private static bool CitaSegundaOpcaoNaComprovacao(RegraDeComprovacao regra) =>
        (regra.DocumentoExigido?.Condicoes.Any(static c => c.Dado == AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao) ?? false)
        || regra.Itens.Any(CitaSegundaOpcaoNaComprovacao);
}
