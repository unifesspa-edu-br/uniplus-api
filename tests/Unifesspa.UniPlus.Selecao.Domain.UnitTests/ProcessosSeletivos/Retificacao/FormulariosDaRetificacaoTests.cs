namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using FormularioLido = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento.FormularioNoDocumento;

public sealed class FormulariosDaRetificacaoTests
{
    [Fact]
    public void De_FormularioOmitido_Retira()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        FormulariosDaRetificacao plano = FormulariosDaRetificacao.De(Documento([]), processo.Declaracao());
        plano.Retirados.Should().BeEquivalentTo(processo.Declaracao().Coleta.Formularios.Select(f => f.Codigo.Valor));
        plano.Obrigatoriedades.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void De_ObrigatoriedadeDiferente_Altera(bool obrigatorio)
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        FormularioProcesso formulario = processo.Declaracao().Coleta.Formularios.Single();
        formulario.RetificarObrigatoriedade(!obrigatorio);
        FormulariosDaRetificacao plano = FormulariosDaRetificacao.De(Documento([new(0, formulario.Codigo.Valor, null) { Obrigatorio = obrigatorio }]), processo.Declaracao());
        plano.Obrigatoriedades.Should().Contain(formulario.Codigo.Valor, obrigatorio);
        plano.Retirados.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void De_ObrigatoriedadeNulaOuIgual_Ignora(bool nula)
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        FormularioProcesso formulario = processo.Declaracao().Coleta.Formularios.Single();
        FormulariosDaRetificacao plano = FormulariosDaRetificacao.De(Documento([new(0, formulario.Codigo.Valor, null) { Obrigatorio = nula ? null : formulario.Obrigatorio }, new(1, null, null) { Obrigatorio = true }]), processo.Declaracao());
        plano.Retirados.Should().BeEmpty();
        plano.Obrigatoriedades.Should().BeEmpty();
    }

    private static DeclaracoesDoDocumento Documento(IReadOnlyList<FormularioLido> formularios) =>
        new(new(null, null, null, null, null, null, null), []) { Formularios = formularios };
}
