namespace Unifesspa.UniPlus.Autorizacao.Application.Mappings;

using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Os eventos que o pedido conta, montados na leitura a partir das colunas, das decisões, do aceite do termo e dos acessos
/// aos anexos, e os que ele acrescenta à trilha da concessão que gerou. Nunca trazem o conteúdo de um anexo, o texto do
/// termo nem o nome de uma ameaça.
/// </summary>
public sealed class EventosDoPedido : IEventosDaOrigem
{
    // O veredicto do anexo é do verificador, que não é pessoa: o autor é o sistema.
    private static readonly IdentidadeDto Verificador = new("uniplus:sistema", "verificador");

    private readonly IPedidoDeConcessaoRepository _repositorio;

    public EventosDoPedido(IPedidoDeConcessaoRepository repositorio)
    {
        ArgumentNullException.ThrowIfNull(repositorio);
        _repositorio = repositorio;
    }

    public TipoDeOrigem Tipo => TipoDeOrigem.Pedido;

    public async Task<IReadOnlyList<EventoDaTrilhaDto>?> ObterAsync(Guid origemId, CancellationToken cancellationToken)
    {
        PedidoDeConcessao? pedido = await _repositorio.ObterParaLeituraAsync(origemId, cancellationToken).ConfigureAwait(false);
        if (pedido is null)
        {
            return null;
        }

        IReadOnlyList<LeituraDoAnexoDoPedido> leituras = await _repositorio
            .ListarLeiturasAsync(origemId, cancellationToken).ConfigureAwait(false);

        return Montar(pedido, leituras);
    }

    public static IReadOnlyList<EventoDaTrilhaDto> Montar(PedidoDeConcessao pedido, IReadOnlyList<LeituraDoAnexoDoPedido> leituras)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(leituras);

        IEnumerable<EventoDaTrilhaDto> eventos =
        [
            .. DoSolicitante(pedido),
            .. DoAceite(pedido),
            .. leituras.Select(DaLeitura),
            .. pedido.Decisoes.SelectMany(DaDecisao),
        ];

        return [.. eventos.OrderBy(e => e.Instante)];
    }

    private static IEnumerable<EventoDaTrilhaDto> DoSolicitante(PedidoDeConcessao pedido)
    {
        IdentidadeDto solicitante = Dto(pedido.Solicitante.Emissor, pedido.Solicitante.ContaId, pedido.Solicitante.Nome);

        return
        [
            EventoDaTrilhaDto.DaPessoa(TipoDoEventoDoHistoricoDaConcessao.PedidoCriado, pedido.CriadoEm, solicitante, $"Justificativa: {pedido.Declaracao.Justificativa}"),
            .. pedido.Anexos.SelectMany(a => DoAnexo(a, solicitante)),
            .. DoCancelamento(pedido, solicitante),
        ];
    }

    private static IEnumerable<EventoDaTrilhaDto> DoAceite(PedidoDeConcessao pedido)
    {
        if (pedido.Beneficiario.AceitouEm is { } aceitouEm && pedido.Beneficiario.Identidade is { } beneficiario)
        {
            yield return EventoDaTrilhaDto.DaPessoa(TipoDoEventoDoHistoricoDaConcessao.BeneficiarioAceitou, aceitouEm, Dto(beneficiario.Emissor, beneficiario.ContaId, beneficiario.Nome), null);
        }

        if (pedido.AceiteDoTermoDeConfidencialidade is { } aceite)
        {
            yield return EventoDaTrilhaDto.DaPessoa(TipoDoEventoDoHistoricoDaConcessao.TermoAceito, aceite.AceitoEm, Dto(aceite.PessoaEmissor, aceite.PessoaContaId, aceite.PessoaNome), $"Versão {aceite.Numero}, resumo {aceite.Resumo}.");
        }
    }

    private static IEnumerable<EventoDaTrilhaDto> DoAnexo(AnexoDoPedido anexo, IdentidadeDto solicitante)
    {
        if (anexo.EnviadoEm is { } enviadoEm)
        {
            yield return EventoDaTrilhaDto.DaPessoa(TipoDoEventoDoHistoricoDaConcessao.AnexoEnviado, enviadoEm, solicitante, $"Anexo {anexo.Id}.");
        }

        if (anexo.VerificadoEm is { } verificadoEm)
        {
            yield return EventoDaTrilhaDto.DoSistema(TipoDoEventoDoHistoricoDaConcessao.AnexoVerificado, verificadoEm, Verificador, $"Anexo {anexo.Id}. SHA-256 do PDF: {anexo.Sha256}.");
        }

        if (anexo.RecusadoEm is { } recusadoEm)
        {
            yield return EventoDaTrilhaDto.DoSistema(TipoDoEventoDoHistoricoDaConcessao.AnexoRecusado, recusadoEm, Verificador, $"Anexo {anexo.Id}. O verificador recusou o documento ou pediu o reenvio.");
        }
    }

    private static EventoDaTrilhaDto DaLeitura(LeituraDoAnexoDoPedido l) =>
        EventoDaTrilhaDto.DaPessoa(TipoDoEventoDoHistoricoDaConcessao.AnexoLido, l.Instante, Dto(l.LeitorEmissor, l.LeitorContaId, l.LeitorNome), $"Anexo {l.AnexoId}.");

    private static EventoDaTrilhaDto[] DaDecisao(DecisaoDoPedido decisao)
    {
        IdentidadeDto decisor = Dto(decisao.DecisorEmissor, decisao.DecisorContaId, decisao.DecisorNome);
        string etapa = $"Etapa: {decisao.Etapa.Codigo()}.";

        return DetalheSemDecisao(decisao.Resultado) is { } detalhe
            ? [EventoDaTrilhaDto.DaPessoa(DoTipo(decisao.Resultado), decisao.Instante, decisor, $"{etapa} {detalhe}")]
            : DaDecisaoTomada(decisao, decisor, etapa);
    }

    private static EventoDaTrilhaDto[] DaDecisaoTomada(DecisaoDoPedido decisao, IdentidadeDto decisor, string etapa)
    {
        string motivo = decisao.Motivo is null ? string.Empty : $" Motivo: {decisao.Motivo}";
        EventoDaTrilhaDto decidida = EventoDaTrilhaDto.DaPessoa(
            DoTipo(decisao.Resultado), decisao.Instante, decisor, $"{etapa} Sensibilidade avaliada: {decisao.SensibilidadeAvaliada}.{motivo}");

        return decisao.Dispensa is { } dispensa
            ? [decidida, EventoDaTrilhaDto.DaPessoa(TipoDoEventoDoHistoricoDaConcessao.SegundaAprovacaoDispensada, decisao.Instante, decisor, $"Motivo: {dispensa}.")]
            : [decidida];
    }

    private static TipoDoEventoDoHistoricoDaConcessao DoTipo(ResultadoDaDecisao resultado) => resultado switch
    {
        ResultadoDaDecisao.Aprovado => TipoDoEventoDoHistoricoDaConcessao.PedidoAprovadoNaEtapa,
        ResultadoDaDecisao.Recusado => TipoDoEventoDoHistoricoDaConcessao.PedidoRecusadoNaEtapa,
        ResultadoDaDecisao.PerfilAlterado => TipoDoEventoDoHistoricoDaConcessao.PerfilAlteradoEntreEtapas,
        ResultadoDaDecisao.PrazoVencido => TipoDoEventoDoHistoricoDaConcessao.PrazoVencidoEntreEtapas,
        ResultadoDaDecisao.TermoExigido => TipoDoEventoDoHistoricoDaConcessao.PedidoDevolvidoPorTermoExigido,
        _ => throw new ArgumentOutOfRangeException(nameof(resultado), resultado, null),
    };

    // A tentativa que não decidiu: o pedido voltou ao gestor ou foi devolvido ao solicitante.
    private static string? DetalheSemDecisao(ResultadoDaDecisao resultado) => resultado switch
    {
        ResultadoDaDecisao.PerfilAlterado => "O perfil mudou depois da aprovação do gestor, e o pedido voltou a aguardá-lo.",
        ResultadoDaDecisao.PrazoVencido => "O prazo definido pelo gestor venceu antes desta aprovação, e o pedido voltou a aguardá-lo.",
        ResultadoDaDecisao.TermoExigido => "O perfil passou a exigir o Termo de Confidencialidade e Responsabilidade depois da criação, e o pedido foi devolvido.",
        _ => null,
    };

    private static IEnumerable<EventoDaTrilhaDto> DoCancelamento(PedidoDeConcessao pedido, IdentidadeDto solicitante)
    {
        if (pedido.Andamento.Situacao == SituacaoDoPedido.Cancelado && pedido.Andamento.EncerradoEm is { } canceladoEm)
        {
            yield return EventoDaTrilhaDto.DaPessoa(TipoDoEventoDoHistoricoDaConcessao.PedidoCancelado, canceladoEm, solicitante, null);
        }
    }

    private static IdentidadeDto Dto(string emissor, string contaId, string? nome) => new(emissor, contaId, nome);
}
