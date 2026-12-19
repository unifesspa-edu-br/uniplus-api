namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class FaseDaEtapaMantidaTests
{
    [Theory]
    [InlineData(null, "ProcessoSeletivo.EtapaSemFaseDeclarada")]
    [InlineData("ausente", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente)]
    public void Ler_EtapaIniciadaComFaseInvalida_RecusaSomenteAFase(string? chave, string codigo)
    {
        ConfiguracaoDeclarada raiz = Configuracao(DocumentoLidoDeTeste.Ler(Documento(Fase(0, "existente"))));
        EtapaProcesso etapa = EtapasLidasDeTeste.Ler([Etapa(0, "anterior", fase: "existente")], Fase(0, "existente")).Etapas.Single();
        ConfiguracaoDeclarada configuracao = new(raiz.Identidade, raiz.Cronograma, new AvaliacaoDeclarada([], [], null), raiz.Vagas, raiz.Exigencias, raiz.Coleta, raiz.DivulgacaoETaxa);
        configuracao = configuracao.ComPartesIncluidas([], [etapa]);
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with { Etapas = [Etapa(0, "anterior", fase: chave)] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        FasesIniciadas iniciadas = new([], etapas: [new EtapaIniciada(etapa.Id, etapa.Nome, true)]);
        AndamentoDasFases andamento = new(raiz.Cronograma.CronogramaFases, [etapa], new() { Instante = LidoEm, FasesIniciadas = iniciadas, ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() });
        AlteracoesDoDocumento alteracoes = new([new("/etapas", etapa.Chave.Valor, "faseChave", "/etapas/0/faseChave", TipoDaAlteracao.CampoAlterado)]);
        FieldError[] erros = [.. lidas.Recusas.Select(r => r.Causa), .. ConferenciaDaMudancaDeFaseDaEtapa.Conferir(alteracoes, andamento, [etapa])];
        erros.Select(e => (e.Field, e.Error.Code)).Should().Equal(("/etapas/0/faseChave", codigo));
    }

    private static CadastrosCitadosNoDocumento CadastrosCompletos()
    {
        CadastrosCitadosNoDocumento fases = Cadastros();
        CadastrosCitadosNoDocumento etapas = CadastrosDasEtapas();
        return new(LidoEm) { TiposFase = fases.TiposFase, Unidades = fases.Unidades, TiposDeEtapa = etapas.TiposDeEtapa, Catalogo = etapas.Catalogo };
    }
}
