namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

public sealed class EnviosDoCadastroTests
{
    private const string Habilitacao = "HABILITACAO";
    private const string Renda = "RENDA";

    private static readonly DateTimeOffset Instante = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Inscricao = Guid.CreateVersion7();
    private static readonly Guid Primeira = Guid.CreateVersion7();
    private static readonly Guid Segunda = Guid.CreateVersion7();

    [Fact(DisplayName = "As respostas vêm dos formulários que a etapa alcança, enviados na inscrição ou em qualquer convocação dela")]
    public void ComAsRespostas_DosFormulariosAlcancadosEmQualquerConvocacao()
    {
        FormularioEnviado daInscricao = Formulario(null, "INSCRICAO");
        FormularioEnviado antes = Formulario(Primeira, Habilitacao);
        FormularioEnviado agora = Formulario(Segunda, Habilitacao);
        FormularioEnviado soNaPrimeira = Formulario(Primeira, Renda);
        FormularioEnviado naoAlcancado = Formulario(Primeira, "MATRICULA");

        EnviosDoCadastro envios = Envios([daInscricao, antes, agora, soNaPrimeira, naoAlcancado, daInscricao with { InscricaoId = Guid.CreateVersion7(), PreenchimentoId = Guid.CreateVersion7() }], []);

        envios.FormulariosRespondidos.Should().BeEquivalentTo(["INSCRICAO", Habilitacao, Renda]);
        envios.ComAsRespostas.Should().BeEquivalentTo(
            [daInscricao.PreenchimentoId, antes.PreenchimentoId, agora.PreenchimentoId, soNaPrimeira.PreenchimentoId]);
    }

    [Fact(DisplayName = "As respostas valem no instante do último envio que as trouxe, de qualquer convocação, sem contar o formulário não alcançado")]
    public void RespondidoEm_UltimoEnvioConsiderado()
    {
        FormularioEnviado[] formularios = [Formulario(null, "INSCRICAO"), Formulario(Primeira, Renda), Formulario(Primeira, "MATRICULA")];
        ComprovanteDoEnvio daInscricao = Comprovante(null, null, 0);
        ComprovanteDoEnvio daRenda = Comprovante(Primeira, Renda, 3);
        ComprovanteDoEnvio naoAlcancado = Comprovante(Primeira, "MATRICULA", 9);

        Envios(formularios, [daRenda, naoAlcancado, daInscricao]).RespondidoEm.Should().Be(daRenda.Instante);
        Envios(formularios[..1], [naoAlcancado, daInscricao]).RespondidoEm.Should().Be(daInscricao.Instante);
        Envios([], []).RespondidoEm.Should().BeNull();
    }

    [Fact(DisplayName = "Vale o comprovante mais recente de cada formulário da convocação, e o último deles diz quando foi o envio")]
    public void ComprovantesDaConvocacao_OMaisRecenteDeCadaFormulario()
    {
        ComprovanteDoEnvio primeiroEnvio = Comprovante(Segunda, Habilitacao, 0);
        ComprovanteDoEnvio reenvio = Comprovante(Segunda, Habilitacao, 2);
        ComprovanteDoEnvio renda = Comprovante(Segunda, Renda, 1);

        EnviosDoCadastro envios = Envios([], [primeiroEnvio, reenvio, renda, Comprovante(Primeira, Habilitacao, 5), Comprovante(null, null, 6)]);

        envios.ComprovantesDaConvocacao.Should().BeEquivalentTo([reenvio, renda]);
        envios.EnviadoEm.Should().Be(reenvio.Instante);
    }

    [Fact(DisplayName = "O comprovante do envio é o da mesma convocação e formulário, e o da inscrição vale para todos os formulários dela")]
    public void ComprovanteDe_SegueAOrigemDoEnvio()
    {
        FormularioEnviado daInscricao = Formulario(null, "INSCRICAO");
        FormularioEnviado antes = Formulario(Primeira, Habilitacao);
        ComprovanteDoEnvio comprovanteDaInscricao = Comprovante(null, null, 0);
        ComprovanteDoEnvio comprovanteDeAntes = Comprovante(Primeira, Habilitacao, 1);

        EnviosDoCadastro envios = Envios([daInscricao, antes], [comprovanteDaInscricao, comprovanteDeAntes, Comprovante(Primeira, Renda, 3), Comprovante(Segunda, Habilitacao, 4)]);

        envios.ComprovanteDe(daInscricao.PreenchimentoId).Should().Be(comprovanteDaInscricao);
        envios.ComprovanteDe(antes.PreenchimentoId).Should().Be(comprovanteDeAntes);
    }

    [Fact(DisplayName = "O envio sem comprovante é incoerência do que foi gravado, e não um documento sem comprovante")]
    public void ComprovanteDe_SemComprovante_Interrompe()
    {
        FormularioEnviado semComprovante = Formulario(Segunda, Habilitacao);

        FluentActions.Invoking(() => Envios([semComprovante], []).ComprovanteDe(semComprovante.PreenchimentoId)).Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "Vale o comprovante mais recente de cada envio: o da inscrição e o de cada formulário em cada convocação")]
    public void MaisRecentesDeCadaEnvio_UmPorInscricaoConvocacaoEFormulario()
    {
        ComprovanteDoEnvio daInscricao = Comprovante(null, null, 0);
        ComprovanteDoEnvio inscricaoCorrigida = Comprovante(null, null, 2);
        ComprovanteDoEnvio naPrimeira = Comprovante(Primeira, Habilitacao, 3);
        ComprovanteDoEnvio renda = Comprovante(Primeira, Renda, 1);
        ComprovanteDoEnvio naSegunda = Comprovante(Segunda, Habilitacao, 5);
        ComprovanteDoEnvio deOutraInscricao = inscricaoCorrigida with { Id = Guid.CreateVersion7(), InscricaoId = Guid.CreateVersion7() };
        EnviosDasInscricoes envios = new([], [daInscricao, inscricaoCorrigida, naPrimeira, renda, naSegunda, deOutraInscricao]);

        envios.MaisRecentesDeCadaEnvio().Should().BeEquivalentTo([inscricaoCorrigida, naPrimeira, renda, naSegunda, deOutraInscricao]);
    }

    [Fact(DisplayName = "Sem formulário enviado na convocação, não há instante de envio")]
    public void EnviadoEm_SemEnvioNaConvocacao_Nulo() => Envios([Formulario(null, "INSCRICAO")], [Comprovante(null, null, 0)]).EnviadoEm.Should().BeNull();

    [Fact(DisplayName = "O vínculo é o do comprovante mais recente desta convocação que o traz, ainda que outro formulário tenha sido enviado depois sem ele")]
    public void Vinculo_DestaConvocacao()
    {
        ComprovanteDoEnvio[] comprovantes = [Comprovante(Segunda, Habilitacao, 0, true), Comprovante(Segunda, Habilitacao, 1, false), Comprovante(Segunda, Renda, 2)];

        Envios([], comprovantes).Vinculo!.PossuiVinculo.Should().BeFalse();
    }

    [Fact(DisplayName = "Cada formulário usa o comprovante dele nesta convocação; o que não foi enviado nela usa o vínculo da convocação")]
    public void VinculoDe_ComprovanteMaisRecenteDeCadaFormulario()
    {
        EnviosDoCadastro envios = Envios([], [Comprovante(Segunda, Habilitacao, 0, true), Comprovante(Segunda, Habilitacao, 1),
            Comprovante(Segunda, Renda, 2, false), Comprovante(Primeira, "OUTRO", 3, true)]);

        envios.VinculoDe(Habilitacao).Should().BeNull();
        envios.VinculoDe(Renda)!.PossuiVinculo.Should().BeFalse();
        envios.VinculoDe("OUTRO")!.PossuiVinculo.Should().BeFalse();
    }

    [Fact(DisplayName = "O vínculo gravado em outra convocação não vale nesta, ainda que as respostas daquele envio valham")]
    public void Vinculo_DeOutraConvocacao()
    {
        ComprovanteDoEnvio deAntes = Comprovante(Primeira, Habilitacao, 5, false);

        EnviosDoCadastro envios = Envios([Formulario(Primeira, Habilitacao)], [deAntes, Comprovante(Segunda, Renda, 6)]);

        envios.ComprovantesDasRespostas.Should().Contain(deAntes);
        envios.Vinculo.Should().BeNull();
    }

    [Fact(DisplayName = "O primeiro envio é o menor entre os formulários obrigatórios desta convocação, e o comprovante do novo envio não o muda")]
    public void PrimeiroEnvio_DosObrigatoriosDestaConvocacao()
    {
        FormularioEnviado[] formularios =
            [Formulario(null, "INSCRICAO", 0), Formulario(Primeira, Habilitacao, 1), Formulario(Segunda, "RECURSO", 2), Formulario(Segunda, Habilitacao, 4), Formulario(Segunda, Renda, 3)];

        Envios(formularios, [Comprovante(Segunda, Renda, 3), Comprovante(Segunda, Renda, 9)]).PrimeiroEnvio.Should().Be(Instante.AddHours(3));
        Envios(formularios[..3], []).PrimeiroEnvio.Should().BeNull();
    }

    private static EnviosDoCadastro Envios(FormularioEnviado[] formularios, ComprovanteDoEnvio[] comprovantes) =>
        new(new(formularios, comprovantes), Inscricao, Segunda, new HashSet<string>(["INSCRICAO", Habilitacao, Renda], StringComparer.Ordinal),
            new HashSet<string>([Habilitacao, Renda], StringComparer.Ordinal));

    private static FormularioEnviado Formulario(Guid? convocacao, string codigo, int horas = 0) =>
        new(Guid.CreateVersion7(), Inscricao, convocacao, codigo, Instante.AddHours(horas));

    private static ComprovanteDoEnvio Comprovante(Guid? convocacao, string? formulario, int horas, bool? possuiVinculo = null) =>
        new(Guid.CreateVersion7(), Inscricao, convocacao, formulario, Instante.AddHours(horas), possuiVinculo is { } possui ? new(possui, Instante) : null);
}
