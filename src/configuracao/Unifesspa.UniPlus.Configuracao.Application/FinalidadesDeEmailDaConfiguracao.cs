namespace Unifesspa.UniPlus.Configuracao.Application;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;

internal sealed class FinalidadesDeEmailDaConfiguracao : IFinalidadesDeEmailDoModulo
{
    public string Modulo => ModuloEmissorDeEmailDaConfiguracao.Nome;

    public IReadOnlyCollection<string> Finalidades { get; } = Array.AsReadOnly<string>(
    [
        AvisosDaProtecaoDoCatalogo.FinalidadeDaSolicitacao,
        AvisosDaProtecaoDoCatalogo.FinalidadeDaManifestacao,
        AvisosDaProtecaoDoCatalogo.FinalidadeDoAceite,
        AvisosDoConviteDeAssinante.FinalidadeDoConvite,
    ]);
}
