namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PublicacaoDeItensSemSecaoTests
{
    [Fact]
    public void Painel_DoisItensSemSecao_IndicadorNaoAtendido()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        int ordem = FormularioDeTeste.PrimeiraOrdemDeInscricao;
        DadoColetado primeiro = DadoColetadoDeTeste.Coletando("DADO_A", ordem).Construir();
        DadoColetado segundo = DadoColetadoDeTeste.Coletando("DADO_B", ordem + 1).Construir();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao,
            [primeiro, segundo, .. FormularioDeTeste.DadosBasicos()]).IsSuccess.Should().BeTrue();

        CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Select(static recusa => (recusa.Field, recusa.Error.Code, recusa.Error.Message)).Should().Equal(
                ("formularios", FormularioProcessoErrorCodes.ItemForaDeSecao, "O item 'DADO_A' precisa estar numa seção do formulário; escolha uma seção existente."),
                ("formularios", FormularioProcessoErrorCodes.ItemForaDeSecao, "O item 'DADO_B' precisa estar numa seção do formulário; escolha uma seção existente."));
        ApoioConformidadePublicabilidadeEstrutural.Item(processo, "formulario_item_fora_de_secao").Ok.Should().BeFalse();
    }

    [Fact]
    public void Itens_ItemEGrupoSemSecao_DevolveAsDuasRecusas()
    {
        ProcessoSeletivo processo = ComGrupoSemSecao(comItem: true);
        CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(Recusa("DADO_A"), Recusa("FAMILIA"));
    }

    [Fact]
    public void Itens_ApenasGrupoSemSecao_DevolveUmaRecusa()
    {
        ProcessoSeletivo processo = ComGrupoSemSecao(comItem: false);
        CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(Recusa("FAMILIA"));
    }

    private static ProcessoSeletivo ComGrupoSemSecao(bool comItem)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        int ordem = FormularioDeTeste.PrimeiraOrdemDeInscricao;
        DadoColetado[] itens = comItem ? [DadoColetadoDeTeste.Coletando("DADO_A", ordem).Construir()] : [];
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("FAMILIA", ordem + 1).NaSecao(null)
            .ComCampos(DadoColetadoDeTeste.Coletando("RENDA", 0).Construir()).Construir();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao,
            [.. itens, .. FormularioDeTeste.DadosBasicos()], grupos: [grupo]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static (string, string, string) Recusa(string codigo) =>
        ("formularios", FormularioProcessoErrorCodes.ItemForaDeSecao, $"O item '{codigo}' precisa estar numa seção do formulário; escolha uma seção existente.");

}
