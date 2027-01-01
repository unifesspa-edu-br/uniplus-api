namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

internal sealed class CenarioDaConsultaDosRecursos
{
    internal CenarioDoEncaminhamento Encaminhamento { get; } = new();
    internal IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    internal INumerosDasInscricoes Numeros { get; } = Substitute.For<INumerosDasInscricoes>();
    internal IIdentificacaoDasInscricoes Identificacao { get; } = Substitute.For<IIdentificacaoDasInscricoes>();
    internal IChamadasPublicadasReader Chamadas { get; } = Substitute.For<IChamadasPublicadasReader>();
    internal Guid FaseId { get; } = Guid.NewGuid();
    internal Guid EtapaId { get; } = Guid.NewGuid();
    internal Guid OutraEtapaId { get; } = Guid.NewGuid();
    internal Guid UnidadeId { get; } = Guid.NewGuid();
    internal Guid OutraUnidadeId { get; } = Guid.NewGuid();
    internal ResultadoDoAcesso Acesso { get; set; } = ResultadoDoAcesso.Permitido;
    internal bool TemNumero { get; set; } = true;
    internal List<JulgamentoDeRecurso> Julgamentos { get; } = [];
    internal List<RecursoQueAguardaBanca> Recursos { get; } = [];
    internal IReexamesDosRecursos Reexames { get; } = Substitute.For<IReexamesDosRecursos>();
    private readonly Dictionary<Guid, int> _porConcluir = [];

    internal CenarioDaConsultaDosRecursos()
    {
        Reexames.ContarPorConcluirAsync(default!, default, default).ReturnsForAnyArgs(c =>
            (IReadOnlyDictionary<Guid, int>)c.Arg<IReadOnlyCollection<Guid>>()
                .Where(id => _porConcluir.GetValueOrDefault(id) > 0)
                .ToDictionary(static id => id, id => _porConcluir[id]));
        Verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(c =>
            DecisaoDeAcessoDeTeste.Tomada(Acesso, c.Arg<PermissionRequirement>(), c.Arg<ResourceContext>()));
        Numeros.LerAsync(default, default!, default).ReturnsForAnyArgs(c =>
            (IReadOnlyDictionary<Guid, string>)c.Arg<IReadOnlyCollection<Guid>>().Where(_ => TemNumero).ToDictionary(static id => id, static _ => "123"));
        Identificacao.LerNomesAsync(default, default!, default).ReturnsForAnyArgs(c =>
            (IReadOnlyDictionary<Guid, string>)c.Arg<IReadOnlyCollection<Guid>>().ToDictionary(static id => id, static _ => "Pessoa"));
        Encaminhamento.Cadastros.ListarParaLeituraAsync(default, default!, default).ReturnsForAnyArgs(
            new Dictionary<Guid, CadastroNaRevisao>());
    }

    internal RecursoQueAguardaBanca Adicionar(Guid? inscricao = null, Guid? etapa = null)
    {
        JulgamentoDeRecurso julgamento = Julgamentos.Count == 0 ? Encaminhamento.Aberto()
            : JulgamentoDeRecurso.Abrir(Julgamentos[0].ProcessoSeletivoId, inscricao ?? Guid.NewGuid(), DecisaoDaClassificacao, Fim);
        if (Julgamentos.Count == 0) Encaminhamento.Vigora(julgamento, ComBancasDeRecurso(CenarioDoRecursoDeUmaChamada.Psr, Guid.NewGuid()));
        Encaminhamento.Recorrer(julgamento, Fim, Guid.NewGuid());
        Julgamentos.Add(julgamento);
        RecursoQueAguardaBanca recurso = new()
        {
            JulgamentoId = julgamento.Id,
            InscricaoId = inscricao ?? julgamento.InscricaoId,
            ChamadaId = null,
            TipoFaseOrigemId = null,
            EtapaProcessoId = etapa ?? EtapaId,
            TipoDeDecisao = julgamento.Contestada.TipoDeDecisao,
            ApresentadoEm = Fim
        };
        Recursos.Add(recurso);
        return recurso;
    }

    internal void EmReexame(RecursoQueAguardaBanca recurso, int porConcluir = 1)
    {
        JulgamentoDeRecurso julgamento = Julgamentos.Single(item => item.Id == recurso.JulgamentoId);
        foreach (RecursoDoJulgamento reunido in julgamento.Recursos)
        {
            _porConcluir[reunido.DecisaoRecorridaId] = porConcluir;
        }
    }

    internal void AntesDoFimDoPrazo(RecursoQueAguardaBanca recurso)
    {
        JulgamentoDeRecurso julgamento = Julgamentos.Single(item => item.Id == recurso.JulgamentoId);
        Encaminhamento.Recorrer(julgamento, Fim.AddHours(1), Guid.NewGuid());
    }

    internal void Preparar()
    {
        Encaminhamento.Julgamentos.ListarQueAguardamBancaAsync(default, default!, default).ReturnsForAnyArgs(Recursos);
        Encaminhamento.Julgamentos.ListarParaEncaminharAsync(default, default!, default).ReturnsForAnyArgs(c =>
            (IReadOnlyList<JulgamentoDeRecurso>)[.. Julgamentos.Where(j => c.Arg<IReadOnlyCollection<Guid>>().Contains(j.Id))]);
    }

    internal Task<Result<PaginaDeRecursosSemBanca>> ListarAsync(int limite = 10, (string SortKey, Guid Id)? depois = null)
    {
        Guid processo = Julgamentos[0].ProcessoSeletivoId;
        FaseComRecursosSemBanca fase = new(processo, FaseId,
            [new(LugarDaDecisao.DaEtapa(EtapaId), new(FaseId, UnidadeId), FaseId, "Fase", "Etapa"),
             new(LugarDaDecisao.DaEtapa(OutraEtapaId), new(FaseId, OutraUnidadeId), FaseId, "Fase", "Outra etapa")]);
        return Criar().ListarAsync(new(fase, new(depois?.Id, depois?.SortKey, limite, PaginationDirection.Next), true), CancellationToken.None);
    }

    private ConsultaDosRecursosSemBanca Criar()
    {
        CenarioDoEncaminhamento c = Encaminhamento;
        ConfiguracaoVigenteDoProcesso versao = new(c.Processos, c.LeitorDaChamada);
        DistribuicaoDoRecursoDeChamada distribuicao = new(new BancasDoRecursoDaChamada(c.Convocacoes, versao), c.Formas, c.Aptidao);
        DestinoForaDeChamada destino = new(Substitute.For<IPrazoDeRecursoRepository>(), new(c.Processos, new EnvelopeCodec()));
        SituacaoDosRecursosSemBanca situacao = new(c.Julgamentos, distribuicao, destino, c.Cadastros, c.Relogio);
        DadosDasPessoasNaAnalise pessoas = new(Numeros, Identificacao, Substitute.For<ILeitorDasRespostasDasInscricoes>());
        InicioDosJulgamentos inicios = new(c.Prazos, Reexames);
        return new(c.Julgamentos, new PaginadorEmMemoria(), situacao, new(new(Verificador)), new(pessoas, c.Cadastros, Chamadas),
            inicios, c.Relogio);
    }
}
