namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As pessoas de uma chamada, com o que cada uma enviou e o que as bancas decidiram, lidas por uma conta com as permissões que o teste der.
/// </summary>
internal sealed class CenarioDasPessoasDoResultado
{
    private readonly List<(Guid InscricaoId, AvaliacaoNaAnalise Avaliacao)> _avaliacoes = [];
    private readonly List<DecisoesDoParecer> _pareceres = [];
    private readonly List<MotivoDeDecisaoDoProcesso> _motivos = [];
    private readonly IUnidadeDaFaseNaVersaoVigente _fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
    private readonly IInscricoesPorNumeroReader _leitor = Substitute.For<IInscricoesPorNumeroReader>();
    private readonly IMotivoDeDecisaoDoProcessoRepository _motivosDoProcesso = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();

    internal CenarioDasPessoasDoResultado()
    {
        _fases.DaFaseAsync(Chamadas.ProcessoId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(pedido => new UnidadeDaFase(pedido.ArgAt<Guid>(1), UnidadesDeTeste.Cga.OrigemId));
        _leitor.PaginarAsync(Chamadas.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<PontoDaPagina>(), Arg.Any<CancellationToken>())
            .Returns(pedido => Pagina(pedido.Arg<IReadOnlyCollection<Guid>>()));
        Verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(pedido => Decidir(pedido.Arg<PermissionRequirement>(), pedido.Arg<ResourceContext?>()));
        ResponderPelasBancas();
    }

    internal CenarioDoResultadoDaChamada Chamadas { get; } = new();

    internal IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();

    internal ICifradorDoParecer Cifrador { get; } = Substitute.For<ICifradorDoParecer>();

    /// <summary>O que a conta que consulta pode; no começo, tudo o que a consulta mostra.</summary>
    internal HashSet<PermissaoSelecao> Permissoes { get; } =
        [PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosInternosConsultar, PermissaoSelecao.DadosSensiveisConsultar];

    /// <summary>O resultado de quem não tem a permissão pedida.</summary>
    internal ResultadoDoAcesso SemPermissao { get; set; } = ResultadoDoAcesso.Negado;

    /// <summary>Uma pessoa convocada que enviou o formulário da habilitação nesta convocação.</summary>
    internal ConvocacaoView QueEnviou(ChamadaPublicadaView chamada, string modalidade = "LB_EP")
    {
        ConvocacaoView convocado = Chamadas.Convocar(chamada, modalidade: modalidade);
        Chamadas.Enviar(convocado.InscricaoId, convocado.Id);
        return convocado;
    }

    /// <summary>A pessoa foi à banca, que ainda não tem parecer que vale.</summary>
    internal void Encaminhar(ConvocacaoView convocado, Guid bancaId, Guid? parecerId = null) =>
        _avaliacoes.Add((convocado.InscricaoId, new(convocado.Id, bancaId, Guid.CreateVersion7(), parecerId, convocado.InscricaoId)));

    internal FaltaVigente RegistrarFalta(ConvocacaoView convocado, Guid bancaId, Guid? motivoId)
    {
        Encaminhar(convocado, bancaId);
        FaltaVigente falta = new(_avaliacoes[^1].Avaliacao.AvaliacaoId, Guid.CreateVersion7(), motivoId);
        Chamadas.Agenda.ListarFaltasVigentesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(falta.AvaliacaoId) ? [falta] : []);
        return falta;
    }

    /// <summary>A banca concluiu a análise da pessoa.</summary>
    internal void Concluir(ConvocacaoView convocado, Guid bancaId, bool deferida, Guid? motivoId = null, params ConteudoDoItemDoParecer[] documentos)
    {
        Guid parecerId = Guid.CreateVersion7();
        Encaminhar(convocado, bancaId, parecerId);
        _pareceres.Add(new(new(parecerId, deferida, motivoId, "Texto de quem avaliou"), documentos));
    }

    /// <summary>Troca a decisão do parecer que vale para a banca, mantendo os demais dados.</summary>
    internal void AlterarDecisao(ConvocacaoView convocado, Guid bancaId, bool deferida, Guid? motivoId = null, params ConteudoDoItemDoParecer[] documentos)
    {
        Guid parecerId = _avaliacoes.Single(item => item.InscricaoId == convocado.InscricaoId
            && item.Avaliacao.ConvocacaoId == convocado.Id && item.Avaliacao.PrimeiraBancaDaAnaliseId == bancaId).Avaliacao.ParecerVigenteId!.Value;
        int indice = _pareceres.FindIndex(parecer => parecer.Conteudo.ParecerId == parecerId);
        _pareceres[indice] = new(_pareceres[indice].Conteudo with { Deferida = deferida, MotivoId = motivoId }, documentos);
    }

    /// <summary>A banca que vota concluiu: o parecer cita ele próprio os itens do edital e não tem decisão por documento.</summary>
    internal void ConcluirPorVotacao(ConvocacaoView convocado, Guid bancaId, Guid motivoId, params string[] itensDoEdital)
    {
        Guid parecerId = Guid.CreateVersion7();
        Encaminhar(convocado, bancaId, parecerId);
        _pareceres.Add(new(new(parecerId, false, motivoId, "Texto de quem avaliou") { ItensDoEdital = itensDoEdital }, []));
    }

    internal static ConteudoDoItemDoParecer Documento(ResultadoDoItemDoParecer resultado, Guid? motivoId = null, params string[] itensDoEdital) =>
        new(Guid.CreateVersion7(), resultado, motivoId, itensDoEdital, "Texto sobre o documento", ArquivosAnalisados.De([]))
        {
            DataDeEmissao = null,
            DataDeVencimento = null,
        };

    /// <summary>O processo escolhe o motivo para o lugar, com a descrição informada, na primeira versão.</summary>
    internal Guid Escolher(LugarDaDecisao lugar, string codigo, string descricao)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new CamposDoMotivo(
            TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), codigo, descricao, null, SentidoDoMotivo.Desfavoravel)).Value!;
        Escolher(lugar, origem);
        return origem.Id;
    }

    internal void Escolher(LugarDaDecisao lugar, MotivoDeDecisao origem) =>
        _motivos.Add(MotivoDeDecisaoDoProcesso.Copiar(Chamadas.ProcessoId, lugar, origem, versaoDeEntrada: 1, justificativa: null));

    internal Task<Result<PaginaDePessoasDoResultadoDto>> ListarAsync(FaseCronograma fase, ChamadaPublicadaView chamada, Guid? produtoId = null)
    {
        AcessoNaFaseDoProcesso acessos = new(Verificador, _fases, new ProjetorDeItens(Verificador, Substitute.For<IDecisoesDaRequisicao>()));
        return new PessoasDoResultadoPreliminar(Chamadas.Localizacao(), _leitor, acessos, Participacao(), new RelogioFixo(Chamadas.Agora)).ListarAsync(
            new(Chamadas.ProcessoId, fase.Id, chamada.ChamadaId, produtoId ?? fase.Produtos.Single().Id,
                new PontoDaPagina(null, null, 20, PaginationDirection.Next)), CancellationToken.None);
    }

    internal ParticipacaoDosConvocados Participacao() => new(new EnvioDosConvocados(Chamadas.Envios),
        new AnalisesDosConvocados(Chamadas.Avaliacoes, Chamadas.Passagem, Chamadas.Agenda), LeituraDosPareceres());

    internal LeituraDosPareceresDosConvocados LeituraDosPareceres() =>
        new(Chamadas.Avaliacoes, Cifrador, _motivosDoProcesso);

    /// <summary>O número que a inscrição tem no cenário.</summary>
    internal static string Numero(Guid inscricaoId) => $"N-{inscricaoId:N}";

    private void ResponderPelasBancas()
    {
        Chamadas.Avaliacoes.ListarDasInscricoesAsync(Arg.Any<ChamadaAvaliada>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => _avaliacoes.Where(a => pedido.Arg<IReadOnlyCollection<Guid>>().Contains(a.InscricaoId)).Select(static a => a.Avaliacao).ToList());
        Chamadas.Avaliacoes.ListarPareceresAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        Cifrador.DecifrarDecisoesAsync(Arg.Any<IReadOnlyList<ParecerDaBanca>>(), Arg.Any<CancellationToken>()).Returns(_ => _pareceres.ToList());
        _motivosDoProcesso.ListarDaVersaoPublicadaAsync(Chamadas.ProcessoId, 1, Arg.Any<CancellationToken>()).Returns(_ => _motivos.ToList());
    }

    private DecisaoDeAcesso Decidir(PermissionRequirement requisito, ResourceContext? resource) => DecisaoDeAcessoDeTeste.Tomada(
        Permissoes.Any(permissao => permissao.Requisito == requisito) && resource?.UnidadeProprietariaId == UnidadesDeTeste.Cga.OrigemId
            ? ResultadoDoAcesso.Permitido
            : SemPermissao,
        requisito, resource);

    private static PaginaDeInscricoesPorNumero Pagina(IReadOnlyCollection<Guid> inscricaoIds) => new(
        [.. inscricaoIds.Select(static id => new InscricaoComNumero { Id = id, Numero = Numero(id) }).OrderBy(static i => i.Numero, StringComparer.Ordinal)],
        null, null);
}
