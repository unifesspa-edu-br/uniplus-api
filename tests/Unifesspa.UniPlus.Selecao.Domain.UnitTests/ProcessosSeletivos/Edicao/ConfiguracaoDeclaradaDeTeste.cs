namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A configuração declarada de um processo em rascunho que só tem o que o teste declara, para testar uma regra sem montar
/// o processo conforme: o teste parte da configuração vazia e acrescenta só o que a regra lê.
/// </summary>
internal static class ConfiguracaoDeclaradaDeTeste
{
    internal static ProcessoSeletivo NovoProcesso() => ProcessoSeletivo.Criar(
        "PS 2026 — SiSU",
        TiposDeProcessoDeTeste.Sisu,
        OrigemCandidatos.InscricaoPropria,
        Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!,
        IdentificadoresDeTeste.Novo());

    internal static ConfiguracaoDeclarada Vazia() => NovoProcesso().Declaracao();

    internal static ConfiguracaoDeclarada ComEtapas(params EtapaProcesso[] etapas)
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirEtapas(etapas, new([])).IsSuccess.Should().BeTrue();

        return processo.Declaracao();
    }

    internal static ConfiguracaoDeclarada ComOrigem(this ConfiguracaoDeclarada configuracao, OrigemNoDocumento origem) =>
        Reconstruir(configuracao, origem: origem);

    internal static ConfiguracaoDeclarada ComColeta(this ConfiguracaoDeclarada configuracao, ColetaDeclarada coleta) =>
        Reconstruir(configuracao, coleta: coleta);

    internal static ConfiguracaoDeclarada ComVagas(this ConfiguracaoDeclarada configuracao, VagasDeclaradas vagas) =>
        Reconstruir(configuracao, vagas: vagas);

    internal static ConfiguracaoDeclarada ComAvaliacao(this ConfiguracaoDeclarada configuracao, AvaliacaoDeclarada avaliacao) =>
        Reconstruir(configuracao, avaliacao: avaliacao);

    internal static ConfiguracaoDeclarada ComExigencias(this ConfiguracaoDeclarada configuracao, ExigenciasDeclaradas exigencias) =>
        Reconstruir(configuracao, exigencias: exigencias);

    private static ConfiguracaoDeclarada Reconstruir(ConfiguracaoDeclarada configuracao, OrigemNoDocumento? origem = null,
        ColetaDeclarada? coleta = null, VagasDeclaradas? vagas = null, AvaliacaoDeclarada? avaliacao = null, ExigenciasDeclaradas? exigencias = null) =>
        new(configuracao.Identidade, configuracao.Cronograma, avaliacao ?? configuracao.Avaliacao, vagas ?? configuracao.Vagas,
            exigencias ?? configuracao.Exigencias, coleta ?? configuracao.Coleta, configuracao.DivulgacaoETaxa)
        { Origem = origem ?? configuracao.Origem };

    internal static ConfiguracaoDeclarada ComCriterios(ConfiguracaoClassificacao classificacao, params CriterioDesempate[] criterios)
    {
        ConfiguracaoDeclarada raiz = ProcessoConformeFactory.Criar().Declaracao();
        return raiz.ComAvaliacao(new AvaliacaoDeclarada(raiz.Avaliacao.Etapas, criterios, classificacao));
    }
}
