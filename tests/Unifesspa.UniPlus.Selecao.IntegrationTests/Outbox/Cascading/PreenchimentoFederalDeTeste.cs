namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;


using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class PreenchimentoFederalDeTeste
{
    internal static void DeclararConformeDistribuicao(ProcessoSeletivo processo)
    {
        if (processo.Preenchimento is not null || processo.DistribuicaoVagas.Count == 0) return;
        if (processo.DistribuicaoVagas.All(oferta => oferta.RegraDistribuicao.Codigo == RegraDeDistribuicaoDeVagas.Lei12711.Codigo()))
            processo.DefinirPreenchimentoDasVagas(Criar()).IsSuccess.Should().BeTrue();
        else
            DeclararParaOfertasInstitucionais(processo);
    }

    internal static PreenchimentoDeclarado Criar() => RegrasDoPreenchimentoDeTeste.Federal();

    internal static PreenchimentoDeclarado SemMomento(PreenchimentoDeclarado preenchimento) => preenchimento with { Momento = null };

    internal static void DeclararParaOfertaInstitucionalAmpla(ProcessoSeletivo processo)
    {
        if (processo.Preenchimento is not null || processo.DistribuicaoVagas.Count == 0) return;
        if (!processo.DistribuicaoVagas.All(oferta => oferta.RegraDistribuicao.Codigo == RegraDeDistribuicaoDeVagas.Institucional.Codigo()
            && oferta.Modalidades.Count == 1 && oferta.Modalidades.Single().Codigo == "AC")) return;
        processo.DefinirPreenchimentoDasVagas(CriarParaAmpla()).IsSuccess.Should().BeTrue();
    }

    internal static void DeclararParaOfertasInstitucionais(ProcessoSeletivo processo)
    {
        if (processo.Preenchimento is not null || processo.DistribuicaoVagas.Count == 0) return;
        if (!processo.DistribuicaoVagas.All(oferta => oferta.RegraDistribuicao.Codigo == RegraDeDistribuicaoDeVagas.Institucional.Codigo())) return;
        processo.DefinirPreenchimentoDasVagas(CriarParaOfertas(processo)).IsSuccess.Should().BeTrue();
    }

    internal static PreenchimentoDeclarado CriarParaOfertas(ProcessoSeletivo processo)
    {
        ModalidadeSelecionada[] modalidades = [.. processo.DistribuicaoVagas.SelectMany(oferta => oferta.Modalidades).DistinctBy(modalidade => modalidade.Codigo)];
        RegraDoCatalogoCitada ocupacao = Regra(RegraDeOcupacaoDasVagas.NaOrdemDeclarada.Codigo());
        RegraDoCatalogoCitada quadro = Regra(RegraDoQuadroDeRemanejamento.DoCadastroDasModalidades.Codigo());
        string?[] ordem = [.. modalidades.Select(modalidade => modalidade.Codigo)];
        LinhaDeclarada?[] linhas = [.. modalidades.Select(modalidade => new LinhaDeclarada(modalidade.Codigo, LinhaDoCadastroDaModalidade.Destinos(modalidade).ToArray()))];
        return new(new(ocupacao), new(quadro), RegrasDoPreenchimentoDeTeste.Momento(), ordem, linhas);
    }

    internal static PreenchimentoDeclarado CriarParaAmpla()
    {
        RegraDoCatalogoCitada ocupacao = Regra(RegraDeOcupacaoDasVagas.NaOrdemDeclarada.Codigo());
        RegraDoCatalogoCitada quadro = Regra(RegraDoQuadroDeRemanejamento.DoCadastroDasModalidades.Codigo());
        return new(new(ocupacao), new(quadro), RegrasDoPreenchimentoDeTeste.Momento(), ["AC"], [new LinhaDeclarada("AC", [])]);
    }

    internal static RegraDoCatalogoCitada Regra(string codigo, string versao = "v1")
    {
        RegraCatalogoSeedItem item = RegraCatalogoSeed.Itens.Single(regra => regra.Codigo == codigo && regra.Versao == versao);
        RegraCatalogo regra = item.ParaRegraDoCatalogo();
        return RegraDoCatalogoCitada.De(regra);
    }
}
