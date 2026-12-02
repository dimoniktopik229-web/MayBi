using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
class Rewriter:CSharpSyntaxRewriter
{
 private bool ui;public Rewriter(bool ui){this.ui=ui;}
 ExpressionSyntax Wrap(ExpressionSyntax value)
 {
  if(value is ConditionalExpressionSyntax choice)return choice.WithWhenTrue(Wrap(choice.WhenTrue)).WithWhenFalse(Wrap(choice.WhenFalse));
  if(value is BinaryExpressionSyntax fallback && fallback.IsKind(SyntaxKind.CoalesceExpression))return fallback.WithRight(Wrap(fallback.Right));
  if(value is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.AddExpression))return binary.WithLeft(Wrap(binary.Left)).WithRight(Wrap(binary.Right));
  if(value is SwitchExpressionSyntax sw)return sw.WithArms(SyntaxFactory.SeparatedList(sw.Arms.Select(a=>a.WithExpression(Wrap(a.Expression)))));
  if(value is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression) && literal.Token.ValueText.Length>0)
   return SyntaxFactory.ParseExpression("Localization.Text("+value.ToString()+")").WithTriviaFrom(value);
  if(value is not InterpolatedStringExpressionSyntax interpolation)return value;
  var format="";var arguments=new List<string>();
  foreach(var part in interpolation.Contents)
   if(part is InterpolatedStringTextSyntax text)format+=text.TextToken.ValueText;
   else if(part is InterpolationSyntax item){format+="{"+arguments.Count+(item.AlignmentClause?.ToString()??"")+(item.FormatClause?.ToString()??"")+"}";arguments.Add(item.Expression.ToString());}
  return SyntaxFactory.ParseExpression("Localization.Format("+SyntaxFactory.Literal(format).Text+(arguments.Count>0?", "+string.Join(", ",arguments):"")+")").WithTriviaFrom(value);
 }
 public override SyntaxNode VisitInvocationExpression(InvocationExpressionSyntax node)
 {
  node=(InvocationExpressionSyntax)base.VisitInvocationExpression(node);var name=node.Expression.ToString();int index=-1;
  if(new[]{"UI.Text","UI.Heading","UI.Label","UI.Button","UI.Card"}.Contains(name))index=0;
  if(name=="Motion.Text")index=1;
  if(node.SyntaxTree.FilePath.EndsWith("SettingsScene.cs") && new[]{"Text","Note","Keys"}.Contains(name))index=0;
  if(ui && node.Expression is MemberAccessExpressionSyntax access && access.Name.ToString()=="ToString" && node.ArgumentList.Arguments.Count>0 && node.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax dateFormat && (dateFormat.Token.ValueText.Contains("MMM") || dateFormat.Token.ValueText.Contains("ddd")))
  {var args=node.ArgumentList.Arguments;if(args.Count==1)args=args.Add(SyntaxFactory.Argument(SyntaxFactory.ParseExpression("Localization.DisplayCulture")));else args=args.Replace(args[1],args[1].WithExpression(SyntaxFactory.ParseExpression("Localization.DisplayCulture")));return node.WithArgumentList(node.ArgumentList.WithArguments(args));}
  if(name=="Motion.Text" && node.ArgumentList.Arguments.Count>1 && System.Text.RegularExpressions.Regex.IsMatch(node.ArgumentList.Arguments[0].ToString(),"[Ss]tatus|[Ss]tate"))
  {var old=node.ArgumentList.Arguments[1];if(!old.Expression.ToString().StartsWith("Localization."))return node.ReplaceNode(old,old.WithExpression(SyntaxFactory.ParseExpression("Localization.Text("+old.Expression+")")));}
  if(name.StartsWith("UI.") && node.ArgumentList.Arguments.Count>0 && !node.ArgumentList.Arguments[0].Expression.ToString().StartsWith("Localization.") && node.ArgumentList.Arguments[0].Expression.ToString().Contains("Settings.Names"))
  {var old=node.ArgumentList.Arguments[0];return node.ReplaceNode(old,old.WithExpression(SyntaxFactory.ParseExpression("Localization.Text("+old.Expression+")")));}

  if(name=="Notify" || name.EndsWith(".Notify") || name=="MessageBox.Show"){foreach(var argument in node.ArgumentList.Arguments.Take(2).ToArray())node=node.ReplaceNode(argument,argument.WithExpression(Wrap(argument.Expression)));return node;}
  if(name=="UI.Named" && node.ArgumentList.Arguments.Count==2 && node.ArgumentList.Arguments[1].Expression is LiteralExpressionSyntax)return node.WithExpression(SyntaxFactory.ParseExpression("UI.LocalizedName"));
  if(name=="UI.Button" && node.ArgumentList.Arguments[0].Expression is InvocationExpressionSyntax caption && caption.Expression.ToString()=="Localization.Text" && caption.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax)
   return node.WithExpression(SyntaxFactory.ParseExpression("UI.CaptionButton")).ReplaceNode(caption,caption.ArgumentList.Arguments[0].Expression);
  if(name.EndsWith("menu.Items.Add",StringComparison.OrdinalIgnoreCase))index=0;
  if((name=="UI.Caption" || name=="UI.CaptionButton" || name=="UI.Input") && node.ArgumentList.Arguments.FirstOrDefault()?.Expression is InvocationExpressionSyntax nested && nested.Expression.ToString()=="Localization.Text")return node.ReplaceNode(nested,nested.ArgumentList.Arguments[0].Expression);
  if(index>=0 && node.ArgumentList.Arguments.Count>index){var old=node.ArgumentList.Arguments[index];return node.ReplaceNode(old,old.WithExpression(Wrap(old.Expression)));}return node;
 }

 public override SyntaxNode VisitAssignmentExpression(AssignmentExpressionSyntax node)
 {
  node=(AssignmentExpressionSyntax)base.VisitAssignmentExpression(node);
  if(!ui)return node;
  bool title=node.Left.ToString()=="Title";
  bool label=node.Left is MemberAccessExpressionSyntax member && new[]{"Text","Header","ToolTip","Content"}.Contains(member.Name.ToString()) ;
  return title || label?node.WithRight(Wrap(node.Right)):node;
 }
 public override SyntaxNode VisitObjectCreationExpression(ObjectCreationExpressionSyntax node)
 {
  node=(ObjectCreationExpressionSyntax)base.VisitObjectCreationExpression(node);
  if(ui && node.Type.ToString()=="ComboBox")
  {
   var items=node.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>().FirstOrDefault(x=>x.Left.ToString()=="ItemsSource")?.Right;
   bool fixedItems=items is ImplicitArrayCreationExpressionSyntax arr && arr.Initializer.Expressions.All(x=>x is LiteralExpressionSyntax);
   var variable=node.Parent as EqualsValueClauseSyntax;var declaration=variable?.Parent as VariableDeclaratorSyntax;
   if(declaration!=null){var adds=node.SyntaxTree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().Where(x=>x.Expression.ToString()==declaration.Identifier.Text+".Items.Add").ToArray();fixedItems|=adds.Length>0 && adds.All(x=>x.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax);}
   if(fixedItems && !(node.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>().Any(x=>x.Left.ToString()=="ItemTemplate")??false))
    node=node.WithInitializer((node.Initializer??SyntaxFactory.InitializerExpression(SyntaxKind.ObjectInitializerExpression)).AddExpressions(SyntaxFactory.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression,SyntaxFactory.IdentifierName("ItemTemplate"),SyntaxFactory.ParseExpression("Localization.OptionTemplate"))));
  }
  if(node.Initializer==null)return node;
  var type=node.Type.ToString();
  if(new[]{"TextBlock","TextBox","Button","MenuItem","CheckBox","Expander","Window","GroupBox","Label"}.Contains(type))
   foreach(var item in node.Initializer.Expressions.OfType<AssignmentExpressionSyntax>().ToArray())
    if(new[]{"Text","Content","Header","Title","ToolTip"}.Contains(item.Left.ToString()))node=node.ReplaceNode(item,item.WithRight(Wrap(item.Right)));
  return node;
 }
}
class Program
{
 static void Main(string[] args){foreach(var file in Directory.GetFiles(args[0],"*.cs",SearchOption.AllDirectories))
 {
  var path=file.Replace('\\','/');if(path.Contains("/obj/")||path.Contains("/bin/")||path.Contains("/Tests/")||path.Contains("/Diagnostics/")||path.EndsWith("/UI.cs")||path.Contains("/Localization"))continue;
  var source=File.ReadAllText(file);var root=CSharpSyntaxTree.ParseText(source,path:file).GetRoot();var changed=new Rewriter(source.Contains("using System.Windows") || path.Contains("/UI/") || new[]{"Settings","Window","View"}.Any(x=>Path.GetFileName(file).Contains(x))).Visit(root).ToFullString();if(changed!=source)File.WriteAllText(file,changed);
 }}
}
