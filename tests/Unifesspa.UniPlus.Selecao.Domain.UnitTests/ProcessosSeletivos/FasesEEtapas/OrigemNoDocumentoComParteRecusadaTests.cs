namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A recusa que quem confere o documento acrescenta à origem: no campo da identificação, depois das que a leitura recusou.</summary>
public sealed class OrigemNoDocumentoComParteRecusadaTests
{
    private static readonly DomainError Causa = new(ProcessoSeletivoErrorCodes.UnidadeAdministradoraNaoEncontrada, "A unidade citada não é a do rascunho.");

    [Fact(DisplayName = "A parte recusada na identificação aponta o campo no ponteiro do documento")]
    public void ComParteRecusadaNaIdentificacao_ApontaOCampo()
    {
        OrigemNoDocumento origem = OrigemNoDocumento.Identidade.ComParteRecusadaNaIdentificacao(IdentidadeDoProcessoDeclarada.CampoDaUnidadeAdministradora, Causa);

        ParteRecusada parte = origem.PartesRecusadas.Should().ContainSingle().Subject;
        parte.Caminho.Should().Be(IdentidadeDoProcessoDeclarada.CampoDaUnidadeAdministradora);
        parte.Causa.Field.Should().Be("/identificacao/unidadeAdministradoraCodigo");
        parte.Causa.Error.Should().Be(Causa);
    }

    [Fact(DisplayName = "A recusa acrescentada vem depois das que a origem já tinha, e a origem de partida não muda")]
    public void ComParteRecusadaNaIdentificacao_VemDepoisDasQueJaExistiam()
    {
        OrigemNoDocumento partida = OrigemNoDocumento.Identidade.ComParteRecusadaNaIdentificacao(IdentidadeDoProcessoDeclarada.CampoDoTipoDeProcesso, Causa);

        OrigemNoDocumento origem = partida.ComParteRecusadaNaIdentificacao(IdentidadeDoProcessoDeclarada.CampoDaUnidadeAdministradora, Causa);

        origem.PartesRecusadas.Select(static parte => parte.Caminho).Should().Equal(
            IdentidadeDoProcessoDeclarada.CampoDoTipoDeProcesso, IdentidadeDoProcessoDeclarada.CampoDaUnidadeAdministradora);
        partida.PartesRecusadas.Should().ContainSingle();
    }

    [Fact(DisplayName = "A posição enviada das listas se mantém na origem com a recusa nova")]
    public void ComParteRecusadaNaIdentificacao_MantemAsPosicoes()
    {
        OrigemNoDocumento origem = OrigemNoDocumento.Identidade.ComParteRecusadaNaIdentificacao(IdentidadeDoProcessoDeclarada.CampoDaUnidadeAdministradora, Causa);

        origem.PosicaoDeOrigem("fases", 3).Should().Be(3);
    }
}
