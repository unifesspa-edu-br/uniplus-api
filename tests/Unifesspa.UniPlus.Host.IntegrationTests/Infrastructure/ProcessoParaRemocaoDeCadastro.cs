namespace Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ProcessoParaRemocaoDeCadastro
{
    internal static AtendimentoEspecializado AtendimentoComDeficiencia(Guid id, string codigo, string nome) =>
        AtendimentoEspecializado.Criar(
            [CondicaoOfertada.Criar(Guid.NewGuid(), "PCD", "Pessoa com deficiência")], [],
            [DeficienciaAtendida.Criar(id, codigo, nome)]).Value!;

    internal static FaseCronograma FaseComBanca(Guid id, TipoDeBanca tipo) =>
        FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "ANALISE_DOCUMENTAL", OrigemDataFase.NaExecucao, false, false, false, false),
            new DecisoesDeCronogramaDaFase(1, null, null, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null),
            [BancaRequerida.Criar(ChaveLocal.Criar("banca").Value!, TiposDeBancaCopiadosDeTeste.De(tipo, id), [], BancasDeTeste.Regra())]).Value!;

    internal static FaseCronograma FaseComCategoria(Guid id, string codigo, string nome) =>
        FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "ANALISE_DOCUMENTAL", OrigemDataFase.NaExecucao, false, false, false, false),
            new DecisoesDeCronogramaDaFase(1, null, null, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null),
            [BancaRequerida.Criar(ChaveLocal.Criar("banca").Value!, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental),
                [CategoriaJulgada.Criar(id, codigo, nome)], BancasDeTeste.Regra())]).Value!;

    internal static TermoExigidoFormulario Termo(Guid id, Guid versaoId) =>
        TermoExigidoFormulario.Criar("TERMO_TESTE", 0,
            new VersaoTermoEscolhida(id, versaoId, "TERMO_TESTE", 1, new ConteudoDaVersaoDoTermo("Termo", "Texto", "Lei", new string('a', 64))),
            null, Obrigatoriedade.Sempre).Value!;

    internal static ProcessoSeletivo Criar(string identificador) =>
        ProcessoSeletivo.Criar("Processo de teste", TiposDeProcessoDeTeste.Sisu,
            OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadorLegivel.Criar(identificador).Value!);
}
